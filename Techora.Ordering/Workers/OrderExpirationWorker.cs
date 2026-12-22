using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Techora.Ordering.Data;
using Techora.Ordering.Entities;
using Techora.Commerce.Services;
using Techora.Ordering.Services;

namespace Techora.Ordering.Workers;

public interface IOrderExpirationProcessor
{
    Task<int> CancelExpiredPendingOrdersAsync(CancellationToken ct = default);
}

public sealed class OrderExpirationProcessor : IOrderExpirationProcessor
{
    private readonly IOrderingDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IVoucherService _voucherService;
    private readonly ILogger<OrderExpirationProcessor> _logger;

    public OrderExpirationProcessor(
        IOrderingDbContext db,
        IStockReservationService stockReservation,
        IVoucherService voucherService,
        ILogger<OrderExpirationProcessor> logger)
    {
        _db = db;
        _stockReservation = stockReservation;
        _voucherService = voucherService;
        _logger = logger;
    }

    public async Task<int> CancelExpiredPendingOrdersAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var expiredOrderIds = await _db.StockReservations
            .AsNoTracking()
            .Where(r => r.Status == ReservationStatus.RESERVED && r.ExpiresAt != null && r.ExpiresAt <= now)
            .Select(r => r.OrderId)
            .Distinct()
            .Take(50)
            .ToListAsync(ct);

        if (expiredOrderIds.Count == 0)
        {
            return 0;
        }

        var cancelledCount = 0;
        foreach (var orderId in expiredOrderIds)
        {
            ct.ThrowIfCancellationRequested();

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, ct);
            if (order is null)
            {
                await _stockReservation.ReleaseStockForOrderAsync(orderId, "Đơn hàng không tồn tại (dọn giữ chỗ hết hạn)", ct);
                continue;
            }

            if (order.Status != "PENDING_PAYMENT")
            {
                continue;
            }

            const string reason = "Tự động hủy đơn do quá thời hạn thanh toán 30 phút";
            await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;

            // Lưu trạng thái hủy + check Version trước khi nhả kho trong cùng transaction.
            order.PaymentStatus = "EXPIRED";
            order.CancelReason = reason;
            OrderStateMachine.TransitionOrder(_db, order, "CANCELLED", null, reason, now);
            await _db.SaveChangesAsync(ct);

            await _stockReservation.ReleaseStockForOrderAsync(order.OrderId, reason, ct);
            if (order.VoucherId.HasValue)
            {
                await _voucherService.DecrementUsageIfPossibleAsync(order.VoucherId.Value, now, ct);
            }

            OrderStateMachine.EnqueueOutbox(
                _db, "Order", order.OrderId.ToString(), "ORDER_EXPIRED", "techora.orders.events",
                new { order.OrderId, order.OrderCode, Reason = reason }, now);

            await _db.SaveChangesAsync(ct);
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }
            cancelledCount++;
            _logger.LogInformation("Auto-cancelled expired order #{OrderCode} and released stock.", order.OrderCode);
        }

        return cancelledCount;
    }
}

public sealed class OrderExpirationBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostEnvironment _env;
    private readonly ILogger<OrderExpirationBackgroundService> _logger;

    public OrderExpirationBackgroundService(
        IServiceScopeFactory scopeFactory,
        IHostEnvironment env,
        ILogger<OrderExpirationBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _env = env;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_env.IsEnvironment("Testing"))
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IOrderExpirationProcessor>();
                await processor.CancelExpiredPendingOrdersAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OrderExpirationBackgroundService encountered an unhandled error.");
            }
        }
    }
}
