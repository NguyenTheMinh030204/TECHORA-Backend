using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Commerce.DTOs;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface IStockReservationService
{
    Task<bool> ReserveStockForOrderAsync(
        long orderId, IReadOnlyList<StockOrderItem> items, int expireMinutes = 30, CancellationToken ct = default);

    Task<bool> ReleaseStockForOrderAsync(long orderId, string reason, CancellationToken ct = default);

    Task<List<ExportedStockItemDto>> ExportStockForOrderAsync(
        long orderId, long? operatorUserId, string? exportNote, CancellationToken ct = default);

    Task<int> ReleaseExpiredReservationsAsync(CancellationToken ct = default);

    Task<(bool Adjusted, int QtyBefore, int ReservedQty)> TryAdjustOnHandAsync(
        long variantId, int actualCount, DateTime now, CancellationToken ct = default);

    Task<int?> RestockOnHandAsync(
        long variantId, int qty, DateTime now, CancellationToken ct = default);
}

public sealed class StockReservationService : IStockReservationService
{
    // Khóa tuần tự khi cập nhật tồn kho trên provider không hỗ trợ transaction thật (ví dụ EF Core InMemory lúc chạy test).
    private static readonly SemaphoreSlim InMemoryMutationLock = new(1, 1);

    private readonly ICommerceDbContext _db;
    private readonly IInventoryResilienceGuard _resilience;
    private readonly ILogger<StockReservationService> _logger;

    public StockReservationService(
        ICommerceDbContext db,
        IInventoryResilienceGuard resilience,
        ILogger<StockReservationService> logger)
    {
        _db = db;
        _resilience = resilience;
        _logger = logger;
    }

    public Task<bool> ReserveStockForOrderAsync(
        long orderId, IReadOnlyList<StockOrderItem> items, int expireMinutes = 30, CancellationToken ct = default)
    {
        if (items.Count == 0)
        {
            return Task.FromResult(true);
        }

        return _resilience.ExecuteAsync(
            token => ExecuteMutationAsync(
                isRelational => ReserveInternalAsync(orderId, items, expireMinutes, isRelational, token),
                commitWhen: ok => ok,
                token),
            ct);
    }

    public Task<bool> ReleaseStockForOrderAsync(long orderId, string reason, CancellationToken ct = default) =>
        _resilience.ExecuteAsync(
            token => ExecuteMutationAsync(
                isRelational => ReleaseInternalAsync(orderId, reason, isRelational, token),
                commitWhen: _ => true,
                token),
            ct);

    public Task<List<ExportedStockItemDto>> ExportStockForOrderAsync(
        long orderId, long? operatorUserId, string? exportNote, CancellationToken ct = default) =>
        _resilience.ExecuteAsync(
            token => ExecuteMutationAsync(
                isRelational => ExportInternalAsync(orderId, operatorUserId, exportNote, isRelational, token),
                commitWhen: _ => true,
                token),
            ct);

    public Task<(bool Adjusted, int QtyBefore, int ReservedQty)> TryAdjustOnHandAsync(
        long variantId, int actualCount, DateTime now, CancellationToken ct = default) =>
        _resilience.ExecuteAsync(
            token => ExecuteMutationAsync<(bool Adjusted, int QtyBefore, int ReservedQty)>(
                async isRelational =>
                {
                    var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == variantId, token);
                    if (inv is null)
                    {
                        inv = new InventoryEntity
                        {
                            VariantId = variantId,
                            OnHandQty = 0,
                            ReservedQty = 0,
                            MinThreshold = 5,
                            UpdatedAt = now
                        };
                        _db.Inventories.Add(inv);
                        await _db.SaveChangesAsync(token);
                    }

                    var qtyBefore = inv.OnHandQty;
                    var reservedQty = inv.ReservedQty;

                    if (isRelational)
                    {
                        var updated = await _db.Database.ExecuteSqlInterpolatedAsync(
                            $"""
                             UPDATE inventories
                             SET on_hand_qty = {actualCount}, updated_at = {now}
                             WHERE variant_id = {variantId} AND reserved_qty <= {actualCount}
                             """, token);
                        if (updated == 0)
                        {
                            var latest = await _db.Inventories.AsNoTracking().FirstOrDefaultAsync(i => i.VariantId == variantId, token);
                            return (false, latest?.OnHandQty ?? qtyBefore, latest?.ReservedQty ?? reservedQty);
                        }
                        return (true, qtyBefore, reservedQty);
                    }

                    if (actualCount < reservedQty)
                    {
                        return (false, qtyBefore, reservedQty);
                    }

                    inv.OnHandQty = actualCount;
                    inv.UpdatedAt = now;
                    await _db.SaveChangesAsync(token);
                    return (true, qtyBefore, reservedQty);
                },
                commitWhen: res => res.Adjusted,
                token),
            ct);

    public Task<int?> RestockOnHandAsync(
        long variantId, int qty, DateTime now, CancellationToken ct = default)
    {
        if (qty <= 0)
        {
            return Task.FromResult<int?>(null);
        }

        return _resilience.ExecuteAsync(
            token => ExecuteMutationAsync<int?>(
                async isRelational =>
                {
                    var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == variantId, token);
                    if (inv is null)
                    {
                        return null;
                    }

                    var qtyBefore = inv.OnHandQty;
                    if (isRelational)
                    {
                        await _db.Database.ExecuteSqlInterpolatedAsync(
                            $"""
                             UPDATE inventories
                             SET on_hand_qty = on_hand_qty + {qty}, updated_at = {now}
                             WHERE variant_id = {variantId}
                             """, token);
                        return qtyBefore;
                    }

                    inv.OnHandQty += qty;
                    inv.UpdatedAt = now;
                    await _db.SaveChangesAsync(token);
                    return qtyBefore;
                },
                commitWhen: _ => true,
                token),
            ct);
    }

    private async Task<T> ExecuteMutationAsync<T>(
        Func<bool, Task<T>> action,
        Func<T, bool> commitWhen,
        CancellationToken ct)
    {
        var isRelational = _db.Database.IsRelational();
        if (!isRelational)
        {
            await InMemoryMutationLock.WaitAsync(ct);
        }

        try
        {
            if (isRelational)
            {
                // Nếu caller đã mở transaction (ví dụ OrdersService), dùng chung để giữ nguyên tính nguyên tử.
                if (_db.Database.CurrentTransaction is not null)
                {
                    return await action(true);
                }

                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                var result = await action(true);
                if (commitWhen(result))
                {
                    await tx.CommitAsync(ct);
                }
                else
                {
                    await tx.RollbackAsync(ct);
                }
                return result;
            }

            return await action(false);
        }
        finally
        {
            if (!isRelational)
            {
                InMemoryMutationLock.Release();
            }
        }
    }

    public async Task<int> ReleaseExpiredReservationsAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var expiredOrderIds = await _db.StockReservations
            .AsNoTracking()
            .Where(r => r.Status == ReservationStatus.RESERVED && r.ExpiresAt != null && r.ExpiresAt <= now)
            .Select(r => r.OrderId)
            .Distinct()
            .ToListAsync(ct);

        var releasedOrders = 0;
        foreach (var orderId in expiredOrderIds)
        {
            if (await ReleaseStockForOrderAsync(orderId, "Hết hạn giữ chỗ 30 phút", ct))
            {
                releasedOrders++;
            }
        }
        return releasedOrders;
    }

    private async Task<bool> ReserveInternalAsync(
        long orderId, IReadOnlyList<StockOrderItem> items, int expireMinutes, bool isRelational, CancellationToken ct)
    {
        // Chống giữ hàng 2 lần cho cùng một đơn nếu request bị gọi lặp.
        var alreadyReserved = await _db.StockReservations
            .AsNoTracking()
            .AnyAsync(r => r.OrderId == orderId
                && (r.Status == ReservationStatus.RESERVED || r.Status == ReservationStatus.CONFIRMED), ct);
        if (alreadyReserved)
        {
            _logger.LogInformation("Order #{OrderId} already has active stock reservation; skipping duplicate reserve.", orderId);
            return true;
        }

        var now = DateTime.UtcNow;
        DateTime? expiresAt = expireMinutes > 0 ? now.AddMinutes(expireMinutes) : null;

        // Sắp xếp theo VariantId tăng dần để khóa dòng DB theo thứ tự cố định, tránh deadlock.
        var sortedItems = items
            .GroupBy(i => i.VariantId)
            .Select(g => new StockOrderItem(g.Key, g.Sum(x => x.Quantity)))
            .OrderBy(i => i.VariantId)
            .ToList();

        var createdReservations = new List<StockReservationEntity>(sortedItems.Count);
        var allReserved = true;

        foreach (var item in sortedItems)
        {
            if (item.Quantity <= 0) continue;

            var updatedRows = await TryReserveAtomicAsync(item.VariantId, item.Quantity, now, isRelational, ct);
            if (updatedRows > 0)
            {
                var res = new StockReservationEntity
                {
                    OrderId = orderId,
                    VariantId = item.VariantId,
                    Quantity = item.Quantity,
                    Status = ReservationStatus.RESERVED,
                    ExpiresAt = expiresAt,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _db.StockReservations.Add(res);
                createdReservations.Add(res);
            }
            else
            {
                allReserved = false;
                break;
            }
        }

        if (!allReserved)
        {
            _logger.LogWarning("Stock reservation failed for order #{OrderId}; rolling back partial reservations.", orderId);
            foreach (var res in createdReservations)
            {
                await ReleaseAtomicAsync(res.VariantId, res.Quantity, now, isRelational, ct);
                _db.Entry(res).State = EntityState.Detached;
            }
            await _db.SaveChangesAsync(ct);
            return false;
        }

        await _db.SaveChangesAsync(ct);
        return true;
    }

    private async Task<bool> ReleaseInternalAsync(long orderId, string reason, bool isRelational, CancellationToken ct)
    {
        var reservations = await _db.StockReservations
            .Where(r => r.OrderId == orderId && r.Status == ReservationStatus.RESERVED)
            .OrderBy(r => r.VariantId)
            .ToListAsync(ct);

        if (reservations.Count == 0)
        {
            return false;
        }

        var now = DateTime.UtcNow;
        foreach (var res in reservations)
        {
            await ReleaseAtomicAsync(res.VariantId, res.Quantity, now, isRelational, ct);
            res.Status = ReservationStatus.RELEASED;
            res.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Released {Count} stock reservations for order #{OrderId} ({Reason}).", reservations.Count, orderId, reason);
        return true;
    }

    private async Task<List<ExportedStockItemDto>> ExportInternalAsync(
        long orderId, long? operatorUserId, string? exportNote, bool isRelational, CancellationToken ct)
    {
        var alreadyExported = await _db.InventoryTransactions
            .AsNoTracking()
            .AnyAsync(t => t.OrderId == orderId && t.TransactionType == "EXPORT", ct);
        if (alreadyExported)
        {
            return [];
        }

        var reservations = await _db.StockReservations
            .Include(r => r.Variant)
            .Where(r => r.OrderId == orderId && r.Status == ReservationStatus.RESERVED)
            .OrderBy(r => r.VariantId)
            .ToListAsync(ct);

        if (reservations.Count == 0)
        {
            return [];
        }

        var now = DateTime.UtcNow;
        var exported = new List<ExportedStockItemDto>(reservations.Count);

        foreach (var res in reservations)
        {
            var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == res.VariantId, ct);
            var qtyBefore = inv?.OnHandQty ?? 0;

            var updated = await TryDeductStockAndReservedAtomicAsync(res.VariantId, res.Quantity, now, isRelational, ct);
            if (updated == 0)
            {
                throw AppException.BadRequest(
                    $"Không đủ tồn kho vật lý để xuất hàng cho biến thể #{res.VariantId}",
                    "INSUFFICIENT_STOCK");
            }

            res.Status = ReservationStatus.CONFIRMED;
            res.UpdatedAt = now;

            var qtyAfter = Math.Max(0, qtyBefore - res.Quantity);
            _db.InventoryTransactions.Add(new InventoryTransactionEntity
            {
                VariantId = res.VariantId,
                OrderId = orderId,
                PerformedByUserId = operatorUserId,
                TransactionType = "EXPORT",
                FormCode = "MB03",
                Quantity = res.Quantity,
                QtyBefore = qtyBefore,
                QtyAfter = qtyAfter,
                Reason = exportNote ?? "Xuất kho vật lý theo đơn hàng MB03",
                CreatedAt = now
            });

            exported.Add(new ExportedStockItemDto(res.Variant.Sku, res.Quantity, qtyAfter));
        }

        await _db.SaveChangesAsync(ct);
        return exported;
    }

    private async Task<int> TryReserveAtomicAsync(
        long variantId, int qty, DateTime now, bool isRelational, CancellationToken ct)
    {
        if (isRelational)
        {
            return await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE inventories
                 SET reserved_qty = reserved_qty + {qty}, updated_at = {now}
                 WHERE variant_id = {variantId} AND (on_hand_qty - reserved_qty) >= {qty}
                 """, ct);
        }

        var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        if (inv is null || inv.OnHandQty - inv.ReservedQty < qty)
        {
            return 0;
        }
        inv.ReservedQty += qty;
        inv.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        return 1;
    }

    private async Task ReleaseAtomicAsync(
        long variantId, int qty, DateTime now, bool isRelational, CancellationToken ct)
    {
        if (isRelational)
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE inventories
                 SET reserved_qty = GREATEST(0, reserved_qty - {qty}), updated_at = {now}
                 WHERE variant_id = {variantId}
                 """, ct);
            return;
        }

        var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        if (inv is not null)
        {
            inv.ReservedQty = Math.Max(0, inv.ReservedQty - qty);
            inv.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
        }
    }

    private async Task<int> TryDeductStockAndReservedAtomicAsync(
        long variantId, int qty, DateTime now, bool isRelational, CancellationToken ct)
    {
        if (isRelational)
        {
            return await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE inventories
                 SET on_hand_qty = on_hand_qty - {qty},
                     reserved_qty = GREATEST(0, reserved_qty - {qty}),
                     updated_at = {now}
                 WHERE variant_id = {variantId} AND on_hand_qty >= {qty}
                 """, ct);
        }

        var inv = await _db.Inventories.FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        if (inv is null || inv.OnHandQty < qty)
        {
            return 0;
        }
        inv.OnHandQty -= qty;
        inv.ReservedQty = Math.Max(0, inv.ReservedQty - qty);
        inv.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);
        return 1;
    }
}
