using Microsoft.EntityFrameworkCore;
using Techora.Ordering.Data;
using Techora.Shared.Contracts;

namespace Techora.Ordering.Services;

public sealed class OrderCodeLookup : IOrderCodeLookup
{
    private readonly IOrderingDbContext _db;

    public OrderCodeLookup(IOrderingDbContext db) => _db = db;

    public async Task<Dictionary<long, string>> GetOrderCodesByIdsAsync(
        IReadOnlyList<long> orderIds, CancellationToken ct = default)
    {
        if (orderIds.Count == 0) return [];
        return await _db.Orders
            .AsNoTracking()
            .Where(o => orderIds.Contains(o.OrderId))
            .Select(o => new { o.OrderId, o.OrderCode })
            .ToDictionaryAsync(x => x.OrderId, x => x.OrderCode, ct);
    }
}
