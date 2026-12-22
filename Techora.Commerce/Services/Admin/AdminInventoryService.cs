using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Commerce.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface IAdminInventoryService
{
    Task<AdminInventoryListResponseDto> GetInventoriesAsync(
        int page, int size, string? keyword, string? status, bool lowStockOnly, CancellationToken ct);

    Task<AdminInventoryDetailResponseDto> GetInventoryDetailAsync(long variantId, CancellationToken ct);

    Task<InventoryAdjustmentResponseDto> AdjustInventoryAsync(
        long operatorUserId, InventoryAdjustmentRequest request, CancellationToken ct);

    Task<PageResponse<InventoryTransactionItemResponseDto>> GetTransactionsAsync(
        int page, int size, string? formCode, string? txnType, string? startDate, string? endDate, CancellationToken ct);

    Task<PageResponse<LowStockItemResponseDto>> GetLowStockAlertsAsync(int page, int size, CancellationToken ct);
}

public sealed class AdminInventoryService : IAdminInventoryService
{
    private readonly ICommerceDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;

    public AdminInventoryService(
        ICommerceDbContext db,
        IStockReservationService stockReservation,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null)
    {
        _db = db;
        _stockReservation = stockReservation;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
    }

    public async Task<AdminInventoryListResponseDto> GetInventoriesAsync(
        int page, int size, string? keyword, string? status, bool lowStockOnly, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Inventories
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.Variant.Sku.ToLower().Contains(kw)
                || i.Variant.Product.Name.ToLower().Contains(kw));
        }

        if (lowStockOnly)
        {
            query = query.Where(i => (i.OnHandQty - i.ReservedQty) <= i.MinThreshold);
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            switch (status.Trim().ToUpperInvariant())
            {
                case "IN_STOCK":
                    query = query.Where(i => (i.OnHandQty - i.ReservedQty) > i.MinThreshold);
                    break;
                case "LOW_STOCK":
                    query = query.Where(i => (i.OnHandQty - i.ReservedQty) <= i.MinThreshold
                        && (i.OnHandQty - i.ReservedQty) > 0);
                    break;
                case "OUT_OF_STOCK":
                    query = query.Where(i => (i.OnHandQty - i.ReservedQty) <= 0);
                    break;
            }
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(i => i.UpdatedAt)
            .ThenByDescending(i => i.InventoryId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var items = rows.Select(MapInventoryItem).ToList();

        // Tính tổng hợp tồn kho trực tiếp bằng SQL aggregation.
        var summaryRow = await _db.Inventories
            .AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                TotalOnHand = g.Sum(x => x.OnHandQty),
                TotalReserved = g.Sum(x => x.ReservedQty),
                TotalAvailable = g.Sum(x => x.OnHandQty > x.ReservedQty ? x.OnHandQty - x.ReservedQty : 0),
                LowStockCount = g.Count(x => (x.OnHandQty - x.ReservedQty) <= x.MinThreshold)
            })
            .FirstOrDefaultAsync(ct);

        var totalOnHand = summaryRow?.TotalOnHand ?? 0;
        var totalReserved = summaryRow?.TotalReserved ?? 0;
        var totalAvailable = summaryRow?.TotalAvailable ?? 0;
        var lowStockCount = summaryRow?.LowStockCount ?? 0;

        var totalPages = (int)Math.Ceiling(total / (double)safeSize);
        return new AdminInventoryListResponseDto
        {
            Content = items,
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            Summary = new InventorySummaryResponseDto(totalOnHand, totalReserved, totalAvailable, lowStockCount)
        };
    }

    public async Task<AdminInventoryDetailResponseDto> GetInventoryDetailAsync(long variantId, CancellationToken ct)
    {
        var variant = await _db.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.VariantId == variantId, ct)
            ?? throw AppException.NotFound(
                $"Không tìm thấy dữ liệu tồn kho cho biến thể ID {variantId}!",
                "ERR_VARIANT_NOT_FOUND");

        var inv = await _db.Inventories
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.VariantId == variantId, ct);

        var recentTxns = await _db.InventoryTransactions
            .AsNoTracking()
            .Include(t => t.Variant)
                .ThenInclude(v => v.Product)
            .Include(t => t.PerformedBy)
            .Where(t => t.VariantId == variantId)
            .OrderByDescending(t => t.TxnId)
            .Take(5)
            .ToListAsync(ct);

        var onHand = inv?.OnHandQty ?? 0;
        var reserved = inv?.ReservedQty ?? 0;
        var available = Math.Max(0, onHand - reserved);
        var minThreshold = inv?.MinThreshold ?? 5;
        var listPrice = variant.CompareAtPrice is > 0 ? variant.CompareAtPrice.Value : variant.SalePrice;

        return new AdminInventoryDetailResponseDto(
            inv?.InventoryId,
            variant.VariantId,
            variant.ProductId,
            variant.Product.Name,
            variant.Sku,
            variant.Color,
            variant.RamGb,
            variant.RomGb,
            variant.ConnectionType ?? "5G",
            listPrice,
            onHand,
            reserved,
            available,
            minThreshold,
            DetermineStatus(available, minThreshold),
            recentTxns.Select(MapTransactionItem).ToList(),
            FormatIsoUtc(inv?.UpdatedAt ?? variant.UpdatedAt));
    }

    public async Task<InventoryAdjustmentResponseDto> AdjustInventoryAsync(
        long operatorUserId, InventoryAdjustmentRequest request, CancellationToken ct)
    {
        if (request.ActualCount is null or < 0)
        {
            throw AppException.BadRequest("Số lượng kiểm kê thực tế không được nhỏ hơn 0!", "ERR_STOCK_ADJUST_INVALID");
        }

        ProductVariantEntity? variant = null;
        if (request.VariantId is > 0)
        {
            variant = await _db.ProductVariants
                .Include(v => v.Product)
                .FirstOrDefaultAsync(v => v.VariantId == request.VariantId.Value, ct);
        }

        if (variant is null && !string.IsNullOrWhiteSpace(request.Sku))
        {
            var sku = request.Sku.Trim();
            variant = await _db.ProductVariants
                .Include(v => v.Product)
                .FirstOrDefaultAsync(v => v.Sku == sku, ct);
        }

        if (variant is null)
        {
            var idLabel = !string.IsNullOrWhiteSpace(request.Sku) ? $"SKU {request.Sku}" : $"ID {request.VariantId}";
            throw AppException.NotFound($"Không tìm thấy dữ liệu tồn kho cho biến thể {idLabel}!", "ERR_VARIANT_NOT_FOUND");
        }

        var operatorUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == operatorUserId, ct);

        var now = DateTime.UtcNow;
        var qtyActual = request.ActualCount.Value;
        var (adjusted, qtyBefore, reservedQty) = await _stockReservation.TryAdjustOnHandAsync(
            variant.VariantId, qtyActual, now, ct);

        if (!adjusted)
        {
            throw AppException.BadRequest(
                $"Lỗi toàn vẹn dữ liệu: Số lượng thực tế kiểm kê ({qtyActual}) không được nhỏ hơn số lượng đang giữ chỗ cho khách (reserved_qty = {reservedQty})!",
                "ERR_STOCK_ADJUST_INVALID");
        }

        var inv = await _db.Inventories.AsNoTracking().FirstAsync(i => i.VariantId == variant.VariantId, ct);
        var qtyChange = qtyActual - qtyBefore;

        var formCode = $"MB05-{now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(1000, 10000)}";
        var txn = new InventoryTransactionEntity
        {
            VariantId = variant.VariantId,
            PerformedByUserId = operatorUserId,
            TransactionType = "ADJUST",
            FormCode = formCode,
            Quantity = qtyChange,
            QtyBefore = qtyBefore,
            QtyAfter = qtyActual,
            Reason = request.Reason?.Trim(),
            CreatedAt = now
        };
        _db.InventoryTransactions.Add(txn);

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = operatorUserId,
            Action = "INVENTORY_ADJUSTMENT",
            EntityName = "Inventories",
            EntityId = inv.InventoryId.ToString(CultureInfo.InvariantCulture),
            OldValue = $"on_hand_qty: {qtyBefore}",
            NewValue = $"on_hand_qty: {qtyActual}, reason: {request.Reason?.Trim()}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("INVENTORY", "ADJUSTED", variant.ProductId, ct);
        }
        _adminRealtime?.Publish("INVENTORY", "ADJUSTED", variant.Sku, $"Đã điều chỉnh tồn kho {variant.Sku} -> {qtyActual}.");

        var availableQty = Math.Max(0, qtyActual - reservedQty);
        return new InventoryAdjustmentResponseDto(
            txn.TxnId,
            formCode,
            variant.VariantId,
            variant.Sku,
            variant.Product.Name,
            qtyBefore,
            qtyActual,
            qtyChange,
            reservedQty,
            availableQty,
            txn.Reason,
            FormatOperatorName(operatorUser, "Thủ kho", "Thủ kho"),
            FormatIsoUtc(txn.CreatedAt));
    }

    public async Task<PageResponse<InventoryTransactionItemResponseDto>> GetTransactionsAsync(
        int page, int size, string? formCode, string? txnType, string? startDate, string? endDate, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        DateTime? parsedStart = null;
        if (!string.IsNullOrWhiteSpace(startDate))
        {
            if (!DateOnly.TryParseExact(startDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                throw AppException.BadRequest("Định dạng ngày lọc startDate không hợp lệ (yêu cầu chuẩn YYYY-MM-DD)!", "ERR_INVALID_DATE_FORMAT");
            }
            parsedStart = d.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        }

        DateTime? parsedEnd = null;
        if (!string.IsNullOrWhiteSpace(endDate))
        {
            if (!DateOnly.TryParseExact(endDate.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d))
            {
                throw AppException.BadRequest("Định dạng ngày lọc endDate không hợp lệ (yêu cầu chuẩn YYYY-MM-DD)!", "ERR_INVALID_DATE_FORMAT");
            }
            parsedEnd = d.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
        }

        var query = _db.InventoryTransactions
            .AsNoTracking()
            .Include(t => t.Variant)
                .ThenInclude(v => v.Product)
            .Include(t => t.PerformedBy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(formCode))
        {
            var fc = formCode.Trim().ToLowerInvariant();
            query = query.Where(t => t.FormCode != null && t.FormCode.ToLower().Contains(fc));
        }

        if (!string.IsNullOrWhiteSpace(txnType))
        {
            var normalized = txnType.Trim().ToUpperInvariant();
            if (normalized is "ADJUST" or "ADJUSTMENT")
            {
                query = query.Where(t => t.TransactionType == "ADJUST" || t.TransactionType == "ADJUSTMENT");
            }
            else
            {
                query = query.Where(t => t.TransactionType.ToUpper() == normalized);
            }
        }

        if (parsedStart.HasValue)
        {
            query = query.Where(t => t.CreatedAt >= parsedStart.Value);
        }

        if (parsedEnd.HasValue)
        {
            query = query.Where(t => t.CreatedAt <= parsedEnd.Value);
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.TxnId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        return PageResponse<InventoryTransactionItemResponseDto>.Of(
            rows.Select(MapTransactionItem).ToList(), safePage, safeSize, total);
    }

    public async Task<PageResponse<LowStockItemResponseDto>> GetLowStockAlertsAsync(int page, int size, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Inventories
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .Where(i => (i.OnHandQty - i.ReservedQty) <= i.MinThreshold);

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderBy(i => i.OnHandQty)
            .ThenByDescending(i => i.UpdatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var items = rows.Select(inv =>
        {
            var available = inv.AvailableQty;
            var deficit = Math.Max(0, inv.MinThreshold - available);
            return new LowStockItemResponseDto(
                inv.VariantId,
                inv.Variant.ProductId,
                inv.Variant.Product.Name,
                inv.Variant.Sku,
                inv.Variant.Color,
                inv.OnHandQty,
                inv.ReservedQty,
                available,
                inv.MinThreshold,
                deficit,
                available <= 0 ? "OUT_OF_STOCK" : "LOW_STOCK",
                Math.Max(10, deficit + 15));
        }).ToList();

        return PageResponse<LowStockItemResponseDto>.Of(items, safePage, safeSize, total);
    }

    private static InventoryItemResponseDto MapInventoryItem(InventoryEntity inv) => new(
        inv.InventoryId,
        inv.VariantId,
        inv.Variant.ProductId,
        inv.Variant.Product.Name,
        inv.Variant.Sku,
        inv.Variant.Color,
        inv.Variant.RomGb,
        inv.OnHandQty,
        inv.ReservedQty,
        inv.AvailableQty,
        inv.MinThreshold,
        DetermineStatus(inv.AvailableQty, inv.MinThreshold),
        FormatIsoUtc(inv.UpdatedAt));

    private static InventoryTransactionItemResponseDto MapTransactionItem(InventoryTransactionEntity txn) => new(
        txn.TxnId,
        txn.Variant?.Sku,
        txn.Variant?.Product?.Name,
        string.IsNullOrWhiteSpace(txn.FormCode) ? "MB03" : txn.FormCode,
        string.IsNullOrWhiteSpace(txn.TransactionType) ? "EXPORT" : txn.TransactionType,
        txn.Quantity,
        txn.QtyBefore,
        txn.QtyAfter,
        txn.OrderId,
        txn.Reason,
        FormatOperatorName(txn.PerformedBy, "Hệ thống", "Thủ kho"),
        FormatIsoUtc(txn.CreatedAt));

    private static string DetermineStatus(int availableQty, int minThreshold) =>
        availableQty <= 0 ? "OUT_OF_STOCK" : (availableQty <= minThreshold ? "LOW_STOCK" : "IN_STOCK");

    private static string FormatOperatorName(UserEntity? user, string nullUserFallback, string defaultRoleLabel)
    {
        if (user is null) return nullUserFallback;
        if (string.IsNullOrWhiteSpace(user.FullName)) return defaultRoleLabel;
        return $"{user.FullName} ({user.Role})";
    }

    private static string FormatIsoUtc(DateTime dt) =>
        DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToString("O");
}
