using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Techora.Api.Data;
using Techora.Api.Infrastructure;
using Techora.Commerce.Services;
using Techora.Identity.DTOs;
using Techora.Identity.Validators;
using Techora.Ordering.Data;
using Techora.Ordering.DTOs;
using Techora.Ordering.Entities;
using Techora.Ordering.Services;
using Techora.Ordering.Validators;
using Techora.Shared.Caching;
using Techora.Shared.Exceptions;

namespace Techora.Tests.Unit;

public sealed class ResilienceValidationAndStateMachineUnitTests
{
    [Theory]
    [InlineData("PENDING_PAYMENT", "WAITING_CONFIRMATION", true)]
    [InlineData("WAITING_CONFIRMATION", "CONFIRMED", true)]
    [InlineData("SHIPPING", "DELIVERED", true)]
    [InlineData("DELIVERED", "COMPLETED", true)]
    [InlineData("CANCELLED", "CONFIRMED", false)]
    [InlineData("DELIVERED", "CANCELLED", false)]
    [InlineData("COMPLETED", "SHIPPING", false)]
    public void OrderStateMachine_CanTransitionOrder_EnforcesValidTransitions(string from, string to, bool expected)
    {
        Assert.Equal(expected, OrderStateMachine.CanTransitionOrder(from, to));
    }

    [Theory]
    [InlineData("READY_TO_PICK", "PICKED", true)]
    [InlineData("PICKED", "IN_TRANSIT", true)]
    [InlineData("IN_TRANSIT", "DELIVERED", true)]
    [InlineData("IN_TRANSIT", "FAILED_DELIVERY", true)]
    [InlineData("DELIVERED", "CANCELLED", false)]
    [InlineData("CANCELLED", "IN_TRANSIT", false)]
    public void OrderStateMachine_CanTransitionShipment_EnforcesValidTransitions(string from, string to, bool expected)
    {
        Assert.Equal(expected, OrderStateMachine.CanTransitionShipment(from, to));
    }

    [Fact]
    public void OrderStateMachine_TransitionOrder_RecordsHistoryAndEnqueuesNotification()
    {
        var mockHistories = new Mock<DbSet<OrderStatusHistoryEntity>>();
        var mockDb = new Mock<IOrderingDbContext>();
        mockDb.Setup(x => x.OrderStatusHistories).Returns(mockHistories.Object);

        var order = new OrderEntity
        {
            OrderId = 42,
            UserId = 7,
            OrderCode = "ORD-20261218-000042",
            Status = "WAITING_CONFIRMATION",
            PaymentStatus = "PAID"
        };

        OrderStateMachine.TransitionOrder(mockDb.Object, order, "CONFIRMED", 1, "Đã xác nhận", DateTime.UtcNow);

        Assert.Equal("CONFIRMED", order.Status);
        Assert.Equal(1, order.Version);
        mockHistories.Verify(h => h.Add(It.Is<OrderStatusHistoryEntity>(e =>
            e.OrderId == 42 && e.PreviousStatus == "WAITING_CONFIRMATION" && e.NewStatus == "CONFIRMED")), Times.Once);
        mockDb.Verify(d => d.AddOrderNotification(
            7, 42, It.Is<string>(t => t.Contains("ORD-20261218-000042")), It.IsAny<string>(), It.IsAny<DateTime>()), Times.Once);
    }

    [Fact]
    public void OrderStateMachine_TransitionOrder_ThrowsBadRequest_OnInvalidTransition()
    {
        var mockDb = new Mock<IOrderingDbContext>();
        var order = new OrderEntity { OrderId = 1, UserId = 1, OrderCode = "ORD-1", Status = "COMPLETED" };

        var ex = Assert.Throws<AppException>(() =>
            OrderStateMachine.TransitionOrder(mockDb.Object, order, "CANCELLED", 1, null, DateTime.UtcNow));

        Assert.Equal(400, ex.StatusCode);
        Assert.Equal("ERR_ORDER_INVALID_STATE", ex.ErrorCode);
    }

    [Fact]
    public void CreateOrderRequestValidator_RejectsUnsupportedPaymentMethod()
    {
        var validator = new CreateOrderRequestValidator();
        var req = new CreateOrderRequest(
            RecipientName: "Nguyen Van A",
            RecipientPhone: "0901234567",
            ShippingAddress: "123 Le Loi, Q1",
            PaymentMethod: "CRYPTO_COIN",
            Items: [new OrderItemRequest(1, 1)]);

        var result = validator.Validate(req);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(CreateOrderRequest.PaymentMethod));
    }

    [Fact]
    public void CreateOrderRequestValidator_RejectsEmptyItemsAndNonPositiveQuantity()
    {
        var validator = new CreateOrderRequestValidator();

        var emptyItems = new CreateOrderRequest("A", "0901234567", "HN", "COD", Items: []);
        Assert.False(validator.Validate(emptyItems).IsValid);

        var badQty = new CreateOrderRequest("A", "0901234567", "HN", "COD", Items: [new OrderItemRequest(1, 0)]);
        Assert.False(validator.Validate(badQty).IsValid);

        var valid = new CreateOrderRequest("A", "0901234567", "HN", "BANK_TRANSFER", Items: [new OrderItemRequest(1, 2)]);
        Assert.True(validator.Validate(valid).IsValid);
    }

    [Fact]
    public void AuthValidators_ValidateLoginAndSixDigitOtp()
    {
        var loginValidator = new LoginInitiateRequestValidator();
        Assert.False(loginValidator.Validate(new LoginInitiateRequest("", "secret")).IsValid);
        Assert.True(loginValidator.Validate(new LoginInitiateRequest("user@techora.vn", "secret")).IsValid);

        var otpValidator = new LoginVerifyOtpRequestValidator();
        Assert.False(otpValidator.Validate(new LoginVerifyOtpRequest("tok", "12ab56")).IsValid);
        Assert.False(otpValidator.Validate(new LoginVerifyOtpRequest("tok", "12345")).IsValid);
        Assert.True(otpValidator.Validate(new LoginVerifyOtpRequest("tok", "123456")).IsValid);
    }

    [Fact]
    public async Task RedisCacheStore_FallbackLock_IsAtomicAndTokenChecked()
    {
        var store = new RedisCacheStore(NullLogger<RedisCacheStore>.Instance, redis: null);
        const string key = "idem:order:99:key-1";

        Assert.True(await store.TryAcquireLockAsync(key, "token-A", TimeSpan.FromSeconds(10)));
        Assert.False(await store.TryAcquireLockAsync(key, "token-B", TimeSpan.FromSeconds(10)));

        // Wrong token must not release another owner's lock.
        await store.ReleaseLockAsync(key, "token-B");
        Assert.False(await store.TryAcquireLockAsync(key, "token-C", TimeSpan.FromSeconds(10)));

        // Owner releases lock; next caller can now acquire.
        await store.ReleaseLockAsync(key, "token-A");
        Assert.True(await store.TryAcquireLockAsync(key, "token-C", TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task OrdersService_CreateOrderAsync_Throws409Conflict_WhenIdempotencyLockIsHeld()
    {
        var dbOpts = new DbContextOptionsBuilder<TechoraDbContext>()
            .UseInMemoryDatabase($"UnitOrders_{Guid.NewGuid():N}")
            .Options;
        await using var db = new TechoraDbContext(dbOpts);

        var mockStock = new Mock<IStockReservationService>();
        var mockVoucher = new Mock<IVoucherService>();
        var mockCache = new Mock<ICacheStore>();
        mockCache
            .Setup(c => c.TryAcquireLockAsync(
                It.Is<string>(k => k == "idem:order:10:dup-key-1"),
                It.IsAny<string>(),
                It.IsAny<TimeSpan>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var svc = new OrdersService(db, mockStock.Object, mockVoucher.Object, mockCache.Object);
        var req = new CreateOrderRequest("A", "0901234567", "HN", "COD", Items: [new OrderItemRequest(1, 1)]);

        var ex = await Assert.ThrowsAsync<AppException>(() =>
            svc.CreateOrderAsync(10, req, "dup-key-1", CancellationToken.None));

        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("ERR_IDEMPOTENCY_IN_PROGRESS", ex.ErrorCode);
    }
}
