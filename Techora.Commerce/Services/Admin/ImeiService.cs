using System.Globalization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Entities;
using Techora.Commerce.Data;
using Techora.Commerce.DTOs;
using Techora.Commerce.Entities;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface IImeiService
{
    Task<AdminImeiListResponseDto> GetImeisAsync(
        int page, int size, long? variantId, long? productId, string? status, string? search, CancellationToken ct = default);

    Task<List<string>> GetAvailableImeisByVariantAsync(long variantId, int limit = 100, CancellationToken ct = default);

    Task<List<string>> GeneratePreviewImeisAsync(long variantId, int count, CancellationToken ct = default);

    Task<ImportImeisResponseDto> ImportStockWithImeisAsync(
        long operatorUserId, ImportImeisRequest request, CancellationToken ct = default);

    Task<AdminImeiItemDto> UpdateImeiStatusAsync(
        long operatorUserId, long imeiId, UpdateImeiStatusRequest request, CancellationToken ct = default);

    Task<List<ImeiHistoryItemDto>> GetImeiHistoryAsync(string imeiCode, CancellationToken ct = default);

    Task<PublicWarrantyLookupDto> LookupWarrantyAsync(string imeiCode, CancellationToken ct = default);
}

public sealed class ImeiService : IImeiService, IImeiManager
{
    private readonly ICommerceDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;
    private readonly IOrderCodeLookup? _orderCodeLookup;

    public ImeiService(
        ICommerceDbContext db,
        IStockReservationService stockReservation,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null,
        IOrderCodeLookup? orderCodeLookup = null)
    {
        _db = db;
        _stockReservation = stockReservation;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
        _orderCodeLookup = orderCodeLookup;
    }

    public async Task<AdminImeiListResponseDto> GetImeisAsync(
        int page, int size, long? variantId, long? productId, string? status, string? search, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeSize = size is <= 0 or > 100 ? 20 : size;

        var query = _db.ProductImeis
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .AsQueryable();

        if (variantId.HasValue && variantId.Value > 0)
        {
            query = query.Where(i => i.VariantId == variantId.Value);
        }
        if (productId.HasValue && productId.Value > 0)
        {
            query = query.Where(i => i.Variant.ProductId == productId.Value);
        }
        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(i => i.Status == normalizedStatus);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(i =>
                i.ImeiCode.ToLower().Contains(kw)
                || i.Variant.Sku.ToLower().Contains(kw)
                || i.Variant.Product.Name.ToLower().Contains(kw));
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(i => i.ImeiId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var summaryRows = await _db.ProductImeis
            .AsNoTracking()
            .GroupBy(x => x.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToListAsync(ct);

        var inStock = summaryRows.FirstOrDefault(x => x.Status == "IN_STOCK")?.Count ?? 0;
        var sold = summaryRows.FirstOrDefault(x => x.Status == "SOLD")?.Count ?? 0;
        var defective = summaryRows.FirstOrDefault(x => x.Status == "DEFECTIVE")?.Count ?? 0;
        var totalPages = (int)Math.Ceiling(total / (double)safeSize);

        var orderIds = rows.Where(r => r.OrderId.HasValue).Select(r => r.OrderId!.Value).Distinct().ToList();
        var orderCodeMap = _orderCodeLookup is not null && orderIds.Count > 0
            ? await _orderCodeLookup.GetOrderCodesByIdsAsync(orderIds, ct)
            : new Dictionary<long, string>();

        return new AdminImeiListResponseDto(
            rows.Select(r => MapImeiDto(r, r.OrderId.HasValue && orderCodeMap.TryGetValue(r.OrderId.Value, out var code) ? code : null)).ToList(),
            safePage,
            safeSize,
            total,
            totalPages,
            safePage < totalPages,
            new AdminImeiSummaryDto(inStock + sold + defective, inStock, sold, defective));
    }

    public async Task<List<string>> GetAvailableImeisByVariantAsync(long variantId, int limit = 100, CancellationToken ct = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 200);
        return await _db.ProductImeis
            .AsNoTracking()
            .Where(i => i.VariantId == variantId && i.Status == "IN_STOCK")
            .OrderBy(i => i.ImeiId)
            .Take(safeLimit)
            .Select(i => i.ImeiCode)
            .ToListAsync(ct);
    }

    public async Task<List<string>> GeneratePreviewImeisAsync(long variantId, int count, CancellationToken ct = default)
    {
        if (count is <= 0 or > 500)
        {
            throw AppException.BadRequest("Số lượng IMEI cần sinh phải từ 1 đến 500.");
        }

        if (!await _db.ProductVariants.AsNoTracking().AnyAsync(v => v.VariantId == variantId, ct))
        {
            throw AppException.NotFound($"Không tìm thấy biến thể ID {variantId}.");
        }

        return await GenerateUniqueLuhnImeisAsync(variantId, count, null, ct);
    }

    public async Task<ImportImeisResponseDto> ImportStockWithImeisAsync(
        long operatorUserId, ImportImeisRequest request, CancellationToken ct = default)
    {
        var variant = await _db.ProductVariants
            .Include(v => v.Product)
            .Include(v => v.Inventory)
            .FirstOrDefaultAsync(v => v.VariantId == request.VariantId, ct)
            ?? throw AppException.NotFound($"Không tìm thấy biến thể ID {request.VariantId}.", "ERR_VARIANT_NOT_FOUND");

        var now = DateTime.UtcNow;
        var hasOwnTx = _db.Database.IsRelational() && _db.Database.CurrentTransaction is null;
        await using var tx = hasOwnTx ? await _db.Database.BeginTransactionAsync(ct) : null;

        var codes = await RegisterVariantImeisCoreAsync(
            variant.VariantId,
            request.Quantity,
            request.ImeiCodes,
            request.AutoGenerate,
            operatorUserId,
            request.Reason ?? $"Nhập kho {request.Quantity} máy cho {variant.Sku}",
            request.WarrantyMonths,
            now,
            ct);

        var qtyBefore = await _stockReservation.RestockOnHandAsync(variant.VariantId, request.Quantity, now, ct)
            ?? variant.Inventory?.OnHandQty ?? 0;
        var qtyAfter = qtyBefore + request.Quantity;

        var formCode = $"MB02-{now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(1000, 10000)}";
        var txn = new InventoryTransactionEntity
        {
            VariantId = variant.VariantId,
            PerformedByUserId = operatorUserId,
            TransactionType = "IMPORT",
            FormCode = formCode,
            Quantity = request.Quantity,
            QtyBefore = qtyBefore,
            QtyAfter = qtyAfter,
            Reason = string.IsNullOrWhiteSpace(request.Reason)
                ? $"Nhập kho {request.Quantity} IMEI"
                : request.Reason.Trim(),
            CreatedAt = now
        };
        _db.InventoryTransactions.Add(txn);

        await _db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("INVENTORY", "IMPORTED", variant.ProductId, ct);
        }
        _adminRealtime?.Publish("INVENTORY", "IMPORTED", variant.Sku, $"Đã nhập {request.Quantity} IMEI cho {variant.Sku}.");

        return new ImportImeisResponseDto(
            txn.TxnId,
            formCode,
            variant.VariantId,
            variant.Sku,
            request.Quantity,
            qtyBefore,
            qtyAfter,
            codes,
            now.ToString("O"));
    }

    public async Task<AdminImeiItemDto> UpdateImeiStatusAsync(
        long operatorUserId, long imeiId, UpdateImeiStatusRequest request, CancellationToken ct = default)
    {
        var imei = await _db.ProductImeis
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .FirstOrDefaultAsync(i => i.ImeiId == imeiId, ct)
            ?? throw AppException.NotFound("Không tìm thấy mã IMEI.");

        var nextStatus = request.Status.Trim().ToUpperInvariant();
        if (nextStatus is not ("IN_STOCK" or "DEFECTIVE"))
        {
            throw AppException.BadRequest("Chỉ có thể chuyển trạng thái thủ công giữa IN_STOCK và DEFECTIVE.");
        }
        if (imei.Status == "SOLD")
        {
            throw AppException.BadRequest("IMEI đã xuất bán cho đơn hàng, không thể đổi trạng thái trực tiếp.");
        }
        if (imei.Status == nextStatus)
        {
            return MapImeiDto(imei);
        }

        var now = DateTime.UtcNow;
        var prevStatus = imei.Status;
        imei.Status = nextStatus;
        imei.Notes = string.IsNullOrWhiteSpace(request.Note) ? imei.Notes : request.Note.Trim();
        imei.UpdatedAt = now;

        // Đồng bộ tồn kho bán lẻ khi chuyển máy giữa kho bán (IN_STOCK) và kho lỗi (DEFECTIVE).
        if (prevStatus == "IN_STOCK" && nextStatus == "DEFECTIVE")
        {
            var (ok, _, reserved) = await _stockReservation.TryAdjustOnHandAsync(
                imei.VariantId,
                Math.Max(0, (await _db.Inventories.AsNoTracking().FirstOrDefaultAsync(x => x.VariantId == imei.VariantId, ct))?.OnHandQty - 1 ?? 0),
                now,
                ct);
            if (!ok)
            {
                throw AppException.BadRequest($"Không thể đánh dấu lỗi vì số lượng giữ chỗ hiện tại là {reserved}.");
            }
        }
        else if (prevStatus == "DEFECTIVE" && nextStatus == "IN_STOCK")
        {
            await _stockReservation.RestockOnHandAsync(imei.VariantId, 1, now, ct);
        }

        _db.ImeiHistories.Add(new ImeiHistoryEntity
        {
            ImeiId = imei.ImeiId,
            Action = "STATUS_UPDATE",
            PerformedByUserId = operatorUserId,
            Note = string.IsNullOrWhiteSpace(request.Note) ? $"{prevStatus} -> {nextStatus}" : request.Note.Trim(),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
        return MapImeiDto(imei);
    }

    public async Task<List<ImeiHistoryItemDto>> GetImeiHistoryAsync(string imeiCode, CancellationToken ct = default)
    {
        var normalized = NormalizeCode(imeiCode);
        var imei = await _db.ProductImeis
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.ImeiCode == normalized, ct)
            ?? throw AppException.NotFound($"Không tìm thấy IMEI {normalized}.");

        var rows = await _db.ImeiHistories
            .AsNoTracking()
            .Include(h => h.PerformedBy)
            .Where(h => h.ImeiId == imei.ImeiId)
            .OrderByDescending(h => h.HistoryId)
            .ToListAsync(ct);

        return rows.Select(h => new ImeiHistoryItemDto(
            h.HistoryId,
            h.Action,
            h.OrderId,
            h.PerformedBy?.FullName,
            h.Note,
            h.CreatedAt.ToString("O"))).ToList();
    }

    public async Task<PublicWarrantyLookupDto> LookupWarrantyAsync(string imeiCode, CancellationToken ct = default)
    {
        var normalized = NormalizeCode(imeiCode);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            throw AppException.BadRequest("Vui lòng nhập mã IMEI/Serial cần tra cứu.");
        }

        var imei = await _db.ProductImeis
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .FirstOrDefaultAsync(i => i.ImeiCode == normalized, ct)
            ?? throw AppException.NotFound($"Không tìm thấy thông tin thiết bị cho mã IMEI/Serial '{normalized}'.");

        var now = DateTime.UtcNow;
        var isActive = imei.WarrantyExpiresAt.HasValue && imei.WarrantyExpiresAt.Value > now;
        int? remainingDays = imei.WarrantyExpiresAt.HasValue
            ? Math.Max(0, (int)Math.Ceiling((imei.WarrantyExpiresAt.Value - now).TotalDays))
            : null;

        return new PublicWarrantyLookupDto(
            imei.ImeiCode,
            imei.Variant.Product.Name,
            BuildVariantDisplayName(imei.Variant),
            imei.Variant.Sku,
            imei.Status,
            imei.WarrantyMonths,
            imei.SoldAt?.ToString("O"),
            imei.WarrantyExpiresAt?.ToString("O"),
            isActive,
            remainingDays);
    }

    public async Task<List<string>> RegisterVariantImeisAsync(
        long variantId,
        int quantity,
        IReadOnlyList<string>? imeiCodes,
        bool autoGenerate,
        long? operatorUserId,
        string? note,
        CancellationToken ct = default,
        int? warrantyMonths = null)
    {
        if (quantity <= 0) return [];

        int effectiveMonths;
        if (warrantyMonths is > 0)
        {
            effectiveMonths = warrantyMonths.Value;
        }
        else
        {
            var policy = await _db.ProductVariants
                .AsNoTracking()
                .Where(v => v.VariantId == variantId)
                .Select(v => v.Product.WarrantyPolicy)
                .FirstOrDefaultAsync(ct);
            effectiveMonths = ParseWarrantyMonths(policy);
        }

        return await RegisterVariantImeisCoreAsync(
            variantId, quantity, imeiCodes, autoGenerate, operatorUserId, note, effectiveMonths, DateTime.UtcNow, ct);
    }

    // Tự động trích xuất số tháng bảo hành từ chuỗi WarrantyPolicy (vd: "24 tháng", "2 năm"), mặc định 12 tháng
    private static int ParseWarrantyMonths(string? warrantyPolicy)
    {
        if (string.IsNullOrWhiteSpace(warrantyPolicy))
        {
            return 12;
        }

        var text = warrantyPolicy.Trim();
        var monthMatch = Regex.Match(text, @"(\d+)\s*(?:tháng|thang|thg|months?|mos?)\b", RegexOptions.IgnoreCase);
        if (monthMatch.Success && int.TryParse(monthMatch.Groups[1].Value, out var months) && months > 0)
        {
            return Math.Clamp(months, 1, 120);
        }

        var yearMatch = Regex.Match(text, @"(\d+)\s*(?:năm|nam|years?|yrs?)\b", RegexOptions.IgnoreCase);
        if (yearMatch.Success && int.TryParse(yearMatch.Groups[1].Value, out var years) && years > 0)
        {
            return Math.Clamp(years * 12, 1, 120);
        }

        return 12;
    }

    public async Task AssignImeisForOrderAsync(
        long orderId,
        IReadOnlyList<OrderImeiAssignment> items,
        long operatorUserId,
        CancellationToken ct = default)
    {
        if (items.Count == 0) return;

        var variantIds = items.Select(i => i.VariantId).Distinct().ToList();
        var trackedVariants = await _db.ProductVariants
            .AsNoTracking()
            .Include(v => v.Product)
            .Where(v => variantIds.Contains(v.VariantId) && v.Product.TrackImei)
            .ToDictionaryAsync(v => v.VariantId, ct);

        if (trackedVariants.Count == 0) return;

        var now = DateTime.UtcNow;
        var usedInOrder = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var alreadyAssignedByItem = await _db.ProductImeis
            .AsNoTracking()
            .Where(i => i.OrderId == orderId && i.OrderItemId.HasValue && i.Status == "SOLD")
            .GroupBy(i => i.OrderItemId!.Value)
            .Select(g => new { OrderItemId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.OrderItemId, x => x.Count, ct);

        foreach (var item in items)
        {
            if (!trackedVariants.TryGetValue(item.VariantId, out var variant))
            {
                continue;
            }

            var provided = (item.ImeiCodes ?? [])
                .Select(NormalizeCode)
                .Where(c => !string.IsNullOrEmpty(c))
                .ToList();

            // Nếu đã gán đủ IMEI ở bước Chuẩn bị hàng (PREPARING) thì không bắt quét lại lúc xuất kho.
            if (provided.Count == 0 && alreadyAssignedByItem.GetValueOrDefault(item.OrderItemId, 0) >= item.Quantity)
            {
                continue;
            }

            if (provided.Count != item.Quantity)
            {
                throw AppException.BadRequest(
                    $"Sản phẩm {variant.Product.Name} ({variant.Sku}) yêu cầu quét đủ {item.Quantity} mã IMEI khi xuất kho (hiện có {provided.Count}).",
                    "ERR_IMEI_REQUIRED");
            }

            foreach (var code in provided)
            {
                if (!usedInOrder.Add(code))
                {
                    throw AppException.BadRequest($"Mã IMEI {code} bị trùng lặp trong cùng phiếu xuất kho.", "ERR_IMEI_DUPLICATE");
                }
            }

            var entities = await _db.ProductImeis
                .Where(i => i.VariantId == item.VariantId && i.Status == "IN_STOCK" && provided.Contains(i.ImeiCode))
                .ToListAsync(ct);

            if (entities.Count != provided.Count)
            {
                var foundSet = entities.Select(e => e.ImeiCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
                var missing = provided.First(c => !foundSet.Contains(c));
                throw AppException.BadRequest(
                    $"IMEI '{missing}' không tồn tại trong kho IN_STOCK của biến thể {variant.Sku}.",
                    "ERR_IMEI_UNAVAILABLE");
            }

            foreach (var entity in entities)
            {
                entity.Status = "SOLD";
                entity.OrderId = orderId;
                entity.OrderItemId = item.OrderItemId;
                entity.SoldAt = now;
                entity.UpdatedAt = now;

                _db.ImeiHistories.Add(new ImeiHistoryEntity
                {
                    Imei = entity,
                    Action = "SOLD",
                    OrderId = orderId,
                    PerformedByUserId = operatorUserId,
                    Note = $"Xuất kho cho đơn #{orderId}",
                    CreatedAt = now
                });
            }
        }
    }

    public async Task ActivateWarrantyForOrderAsync(long orderId, DateTime deliveredAtUtc, CancellationToken ct = default)
    {
        var imeis = await _db.ProductImeis
            .Where(i => i.OrderId == orderId && i.Status == "SOLD" && !i.WarrantyExpiresAt.HasValue)
            .ToListAsync(ct);

        if (imeis.Count == 0) return;

        foreach (var imei in imeis)
        {
            var months = imei.WarrantyMonths > 0 ? imei.WarrantyMonths : 12;
            imei.WarrantyExpiresAt = deliveredAtUtc.AddMonths(months);
            imei.UpdatedAt = deliveredAtUtc;

            _db.ImeiHistories.Add(new ImeiHistoryEntity
            {
                ImeiId = imei.ImeiId,
                Action = "WARRANTY_ACTIVE",
                OrderId = orderId,
                Note = $"Kích hoạt bảo hành {months} tháng đến {imei.WarrantyExpiresAt:yyyy-MM-dd}",
                CreatedAt = deliveredAtUtc
            });
        }
    }

    public async Task HandleReturnImeisAsync(
        long orderId,
        long variantId,
        int quantity,
        bool intact,
        long operatorUserId,
        string? note,
        CancellationToken ct = default)
    {
        if (quantity <= 0) return;

        var soldImeis = await _db.ProductImeis
            .Where(i => i.OrderId == orderId && i.VariantId == variantId && i.Status == "SOLD")
            .OrderBy(i => i.ImeiId)
            .Take(quantity)
            .ToListAsync(ct);

        if (soldImeis.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var imei in soldImeis)
        {
            if (intact)
            {
                imei.Status = "IN_STOCK";
                imei.OrderId = null;
                imei.OrderItemId = null;
                imei.SoldAt = null;
                imei.WarrantyExpiresAt = null;
                imei.UpdatedAt = now;

                _db.ImeiHistories.Add(new ImeiHistoryEntity
                {
                    ImeiId = imei.ImeiId,
                    Action = "RETURN_RESTOCK",
                    OrderId = orderId,
                    PerformedByUserId = operatorUserId,
                    Note = note ?? $"Nhập lại kho bán lẻ từ đơn đổi trả #{orderId}",
                    CreatedAt = now
                });
            }
            else
            {
                imei.Status = "DEFECTIVE";
                imei.UpdatedAt = now;

                _db.ImeiHistories.Add(new ImeiHistoryEntity
                {
                    ImeiId = imei.ImeiId,
                    Action = "RETURN_DEFECTIVE",
                    OrderId = orderId,
                    PerformedByUserId = operatorUserId,
                    Note = note ?? $"Ghi nhận máy lỗi từ đơn đổi trả #{orderId}",
                    CreatedAt = now
                });
            }
        }
    }

    public Task<Dictionary<long, List<string>>> GetOrderItemImeisAsync(long orderId, CancellationToken ct = default)
        => GetOrderItemImeisByOrderIdsAsync([orderId], ct);

    public async Task<Dictionary<long, List<string>>> GetOrderItemImeisByOrderIdsAsync(
        IReadOnlyList<long> orderIds, CancellationToken ct = default)
    {
        if (orderIds.Count == 0) return [];
        var rows = await _db.ProductImeis
            .AsNoTracking()
            .Where(i => i.OrderId.HasValue && orderIds.Contains(i.OrderId.Value) && i.OrderItemId.HasValue)
            .OrderBy(i => i.ImeiId)
            .Select(i => new { OrderItemId = i.OrderItemId!.Value, i.ImeiCode })
            .ToListAsync(ct);

        return rows
            .GroupBy(x => x.OrderItemId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ImeiCode).ToList());
    }

    public async Task<Dictionary<long, List<string>>> GetOrderImeisBatchAsync(
        IReadOnlyList<long> orderIds, CancellationToken ct = default)
    {
        if (orderIds.Count == 0) return [];
        var rows = await _db.ProductImeis
            .AsNoTracking()
            .Where(i => i.OrderId.HasValue && orderIds.Contains(i.OrderId.Value))
            .OrderBy(i => i.ImeiId)
            .Select(i => new { OrderId = i.OrderId!.Value, i.ImeiCode })
            .ToListAsync(ct);

        return rows
            .GroupBy(x => x.OrderId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ImeiCode).ToList());
    }

    public async Task<Dictionary<long, List<string>>> GetAvailableImeisByVariantsAsync(
        IReadOnlyList<long> variantIds, int limitPerVariant = 100, CancellationToken ct = default)
    {
        if (variantIds.Count == 0) return [];
        var rows = await _db.ProductImeis
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId) && i.Status == "IN_STOCK")
            .OrderBy(i => i.ImeiId)
            .Select(i => new { i.VariantId, i.ImeiCode })
            .ToListAsync(ct);

        return rows
            .GroupBy(x => x.VariantId)
            .ToDictionary(g => g.Key, g => g.Take(limitPerVariant).Select(x => x.ImeiCode).ToList());
    }

    public async Task ReleaseImeisForOrderAsync(
        long orderId, long? operatorUserId, string? note, CancellationToken ct = default)
    {
        var imeis = await _db.ProductImeis
            .Where(i => i.OrderId == orderId && i.Status == "SOLD")
            .ToListAsync(ct);

        if (imeis.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var imei in imeis)
        {
            imei.Status = "IN_STOCK";
            imei.OrderId = null;
            imei.OrderItemId = null;
            imei.SoldAt = null;
            imei.WarrantyExpiresAt = null;
            imei.UpdatedAt = now;

            _db.ImeiHistories.Add(new ImeiHistoryEntity
            {
                ImeiId = imei.ImeiId,
                Action = "RETURN_RESTOCK",
                OrderId = orderId,
                PerformedByUserId = operatorUserId,
                Note = note ?? $"Hoàn IMEI về kho do hủy đơn #{orderId}",
                CreatedAt = now
            });
        }
    }

    private async Task<List<string>> RegisterVariantImeisCoreAsync(
        long variantId,
        int quantity,
        IReadOnlyList<string>? imeiCodes,
        bool autoGenerate,
        long? operatorUserId,
        string? note,
        int warrantyMonths,
        DateTime now,
        CancellationToken ct)
    {
        var normalizedCodes = (imeiCodes ?? [])
            .Select(NormalizeCode)
            .Where(c => !string.IsNullOrEmpty(c))
            .ToList();

        List<string> finalCodes;
        if (normalizedCodes.Count > 0)
        {
            if (normalizedCodes.Count != quantity)
            {
                throw AppException.BadRequest(
                    $"Số lượng mã IMEI ({normalizedCodes.Count}) phải khớp đúng số lượng nhập ({quantity}).",
                    "ERR_IMEI_COUNT_MISMATCH");
            }
            if (normalizedCodes.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalizedCodes.Count)
            {
                throw AppException.BadRequest("Danh sách IMEI chứa mã bị trùng lặp.", "ERR_IMEI_DUPLICATE");
            }

            foreach (var code in normalizedCodes)
            {
                if (code.Length < 8 || code.Length > 64)
                {
                    throw AppException.BadRequest($"Mã IMEI/Serial '{code}' không hợp lệ (độ dài 8–64 ký tự).");
                }
            }

            var existing = await _db.ProductImeis
                .AsNoTracking()
                .Where(i => normalizedCodes.Contains(i.ImeiCode))
                .Select(i => i.ImeiCode)
                .ToListAsync(ct);
            if (existing.Count > 0)
            {
                throw AppException.Conflict($"Mã IMEI '{existing[0]}' đã tồn tại trong hệ thống.");
            }
            finalCodes = normalizedCodes;
        }
        else if (autoGenerate)
        {
            finalCodes = await GenerateUniqueLuhnImeisAsync(variantId, quantity, null, ct);
        }
        else
        {
            throw AppException.BadRequest(
                $"Sản phẩm quản lý theo IMEI yêu cầu nhập đủ {quantity} mã IMEI hoặc bật tự động sinh.",
                "ERR_IMEI_REQUIRED");
        }

        foreach (var code in finalCodes)
        {
            var entity = new ProductImeiEntity
            {
                VariantId = variantId,
                ImeiCode = code,
                Status = "IN_STOCK",
                WarrantyMonths = warrantyMonths > 0 ? warrantyMonths : 12,
                Notes = note,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.ProductImeis.Add(entity);
            _db.ImeiHistories.Add(new ImeiHistoryEntity
            {
                Imei = entity,
                Action = "IMPORT",
                PerformedByUserId = operatorUserId,
                Note = note ?? "Nhập kho IMEI",
                CreatedAt = now
            });
        }

        return finalCodes;
    }

    private async Task<List<string>> GenerateUniqueLuhnImeisAsync(
        long variantId, int count, IReadOnlySet<string>? exclude, CancellationToken ct)
    {
        var tac = $"35{(Math.Abs(variantId) % 900000 + 100000):D6}";
        var generated = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        while (generated.Count < count)
        {
            var batchNeed = Math.Min(count - generated.Count + 10, 600);
            var candidates = new List<string>(batchNeed);
            for (var i = 0; i < batchNeed; i++)
            {
                var snr = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6", CultureInfo.InvariantCulture);
                var body14 = tac + snr;
                var full15 = body14 + ComputeLuhnCheckDigit(body14);
                if ((exclude is null || !exclude.Contains(full15)) && !generated.Contains(full15))
                {
                    candidates.Add(full15);
                }
            }

            if (candidates.Count == 0) continue;

            var collided = await _db.ProductImeis
                .AsNoTracking()
                .Where(x => candidates.Contains(x.ImeiCode))
                .Select(x => x.ImeiCode)
                .ToListAsync(ct);
            var collidedSet = collided.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var c in candidates)
            {
                if (!collidedSet.Contains(c))
                {
                    generated.Add(c);
                    if (generated.Count >= count) break;
                }
            }
        }

        return generated.ToList();
    }

    private static char ComputeLuhnCheckDigit(string digits14)
    {
        var sum = 0;
        for (var i = 0; i < digits14.Length; i++)
        {
            var d = digits14[i] - '0';
            if (i % 2 == 1)
            {
                d *= 2;
                if (d > 9) d -= 9;
            }
            sum += d;
        }
        var check = (10 - (sum % 10)) % 10;
        return (char)('0' + check);
    }

    private static string NormalizeCode(string? raw) => (raw ?? string.Empty).Trim().ToUpperInvariant();

    private static string BuildVariantDisplayName(ProductVariantEntity v)
    {
        var parts = new[]
        {
            v.RamGb.HasValue ? $"{v.RamGb}GB" : null,
            v.RomGb.HasValue ? (v.RomGb >= 1024 ? "1TB" : $"{v.RomGb}GB") : null,
            v.Color
        }.Where(s => !string.IsNullOrWhiteSpace(s));
        var name = string.Join(" / ", parts);
        return string.IsNullOrWhiteSpace(name) ? v.Sku : name;
    }

    private static AdminImeiItemDto MapImeiDto(ProductImeiEntity i) => MapImeiDto(i, null);

    private static AdminImeiItemDto MapImeiDto(ProductImeiEntity i, string? orderCode) => new(
        i.ImeiId,
        i.ImeiCode,
        i.VariantId,
        i.Variant.Sku,
        i.Variant.ProductId,
        i.Variant.Product.Name,
        BuildVariantDisplayName(i.Variant),
        i.Status,
        i.OrderId,
        i.OrderItemId,
        i.WarrantyMonths,
        i.SoldAt?.ToString("O"),
        i.WarrantyExpiresAt?.ToString("O"),
        i.Notes,
        i.CreatedAt.ToString("O"),
        i.UpdatedAt.ToString("O"),
        orderCode);
}
