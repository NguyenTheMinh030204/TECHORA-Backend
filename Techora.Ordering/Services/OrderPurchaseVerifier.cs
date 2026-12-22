using Microsoft.EntityFrameworkCore;
using Techora.Ordering.Data;
using Techora.Shared.Contracts;

namespace Techora.Ordering.Services;

public sealed class OrderPurchaseVerifier : IOrderPurchaseVerifier
{
    private readonly IOrderingDbContext _db;

    public OrderPurchaseVerifier(IOrderingDbContext db) => _db = db;

    public Task<bool> VerifyDeliveredPurchaseAsync(
        long userId, long orderItemId, long productId, CancellationToken ct = default) =>
        _db.OrderItems
            .AsNoTracking()
            .AnyAsync(oi =>
                oi.OrderItemId == orderItemId
                && oi.Variant.ProductId == productId
                && oi.Order.UserId == userId
                && (oi.Order.Status == "DELIVERED" || oi.Order.Status == "COMPLETED"), ct);
}
