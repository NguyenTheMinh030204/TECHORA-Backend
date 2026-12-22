using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Commerce.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface IPromotionService
{
    Task<List<ActivePromotionResponseDto>> GetActivePromotionsAsync(CancellationToken ct);
    Task<PageResponse<AdminPromotionItemResponseDto>> GetAdminPromotionsAsync(int page, int size, string? status, CancellationToken ct);
    Task<CreatePromotionResponseDto> CreatePromotionAsync(long adminUserId, CreatePromotionRequest request, CancellationToken ct);
    Task<UpdatePromotionStatusResponseDto> UpdatePromotionStatusAsync(long adminUserId, long id, UpdatePromotionStatusRequest request, CancellationToken ct);
    Task DeletePromotionAsync(long adminUserId, long id, CancellationToken ct);
}

public sealed class PromotionService : IPromotionService
{
    private static readonly HashSet<string> ValidStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "UPCOMING", "ACTIVE", "PAUSED", "ENDED"
    };

    private readonly ICommerceDbContext _db;

    public PromotionService(ICommerceDbContext db) => _db = db;

    public async Task<List<ActivePromotionResponseDto>> GetActivePromotionsAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var promotions = await _db.Promotions
            .AsNoTracking()
            .Where(p => p.IsActive
                && p.Status != "PAUSED"
                && p.Status != "ENDED"
                && (p.StartDate == null || p.StartDate <= now)
                && (p.EndDate == null || p.EndDate >= now))
            .OrderBy(p => p.EndDate)
            .ThenByDescending(p => p.PromotionId)
            .ToListAsync(ct);

        var variantsByPromo = await MapVariantsByPromotionIdsAsync(promotions.Select(p => p.PromotionId).ToList(), ct);

        return promotions.Select(p => new ActivePromotionResponseDto(
            p.PromotionId,
            p.PromotionName,
            p.Description,
            FormatIsoUtc(p.StartDate),
            FormatIsoUtc(p.EndDate),
            p.ResolveStatus(now),
            variantsByPromo.GetValueOrDefault(p.PromotionId, []))).ToList();
    }

    public async Task<PageResponse<AdminPromotionItemResponseDto>> GetAdminPromotionsAsync(
        int page, int size, string? status, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;
        var now = DateTime.UtcNow;

        var query = _db.Promotions
            .AsNoTracking()
            .Include(p => p.CreatedBy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var target = status.Trim().ToUpperInvariant();
            query = target switch
            {
                "PAUSED" => query.Where(p => !p.IsActive || p.Status == "PAUSED"),
                "ENDED" => query.Where(p => p.IsActive && p.Status != "PAUSED" && (p.Status == "ENDED" || (p.EndDate != null && p.EndDate < now))),
                "UPCOMING" => query.Where(p => p.IsActive && p.Status != "PAUSED" && p.Status != "ENDED" && (p.EndDate == null || p.EndDate >= now) && p.StartDate != null && p.StartDate > now),
                "ACTIVE" => query.Where(p => p.IsActive && p.Status != "PAUSED" && p.Status != "ENDED" && (p.EndDate == null || p.EndDate >= now) && (p.StartDate == null || p.StartDate <= now)),
                _ => query.Where(_ => false)
            };
        }

        var total = await query.LongCountAsync(ct);
        var pageItems = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.PromotionId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var variantsByPromo = await MapVariantsByPromotionIdsAsync(pageItems.Select(p => p.PromotionId).ToList(), ct);

        var dtos = pageItems.Select(p =>
        {
            var vars = variantsByPromo.GetValueOrDefault(p.PromotionId, []);
            return new AdminPromotionItemResponseDto(
                p.PromotionId,
                p.PromotionName,
                p.Description,
                FormatIsoUtc(p.StartDate),
                FormatIsoUtc(p.EndDate),
                p.ResolveStatus(now),
                vars.Count,
                FormatCreatedBy(p.CreatedBy),
                FormatIsoUtc(p.CreatedAt)!,
                vars);
        }).ToList();

        return PageResponse<AdminPromotionItemResponseDto>.Of(dtos, safePage, safeSize, total);
    }

    public async Task<CreatePromotionResponseDto> CreatePromotionAsync(
        long adminUserId, CreatePromotionRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var startAt = ParseIsoDateTime(request.StartAt, "startAt");
        var endAt = ParseIsoDateTime(request.EndAt, "endAt");

        if (startAt < now.AddMinutes(-2))
        {
            throw AppException.BadRequest("Thời gian bắt đầu (startAt) không được ở trong quá khứ!", "INVALID_REQUEST");
        }
        if (endAt <= now)
        {
            throw AppException.BadRequest("Thời gian kết thúc (endAt) phải ở trong tương lai!", "INVALID_REQUEST");
        }
        if (startAt >= endAt)
        {
            throw AppException.BadRequest("Thời gian bắt đầu (startAt) phải trước thời gian kết thúc (endAt)!", "INVALID_REQUEST");
        }

        var reqVariants = request.Variants ?? [];
        if (reqVariants.Count == 0)
        {
            throw AppException.BadRequest("Danh sách biến thể áp dụng không được để trống", "INVALID_REQUEST");
        }

        var requestedIds = reqVariants.Where(v => v.VariantId.HasValue).Select(v => v.VariantId!.Value).Distinct().ToList();
        var variantById = await _db.ProductVariants
            .Include(v => v.Product)
            .Where(v => requestedIds.Contains(v.VariantId))
            .ToDictionaryAsync(v => v.VariantId, ct);

        var seenIds = new HashSet<long>();
        var validated = new List<(ProductVariantEntity Variant, decimal PromoPrice)>(reqVariants.Count);

        foreach (var item in reqVariants)
        {
            if (item.VariantId is null or <= 0)
            {
                throw AppException.BadRequest("Mã biến thể (variantId) không hợp lệ.", "INVALID_REQUEST");
            }

            if (!seenIds.Add(item.VariantId.Value))
            {
                throw AppException.BadRequest(
                    $"Biến thể ID {item.VariantId.Value} bị trùng lặp trong cùng chiến dịch!",
                    "INVALID_REQUEST");
            }

            if (!variantById.TryGetValue(item.VariantId.Value, out var variant))
            {
                throw AppException.NotFound(
                    $"Không tìm thấy biến thể sản phẩm ID {item.VariantId.Value}!",
                    "ERR_VARIANT_NOT_FOUND");
            }

            var currentSellingPrice = variant.SalePrice > 0 ? variant.SalePrice : variant.ListPrice;
            if (item.PromoPrice is null or <= 0 || item.PromoPrice.Value >= currentSellingPrice)
            {
                throw AppException.BadRequest(
                    $"Giá khuyến mãi ({item.PromoPrice?.ToString(CultureInfo.InvariantCulture) ?? "null"}đ) phải lớn hơn 0 và nhỏ hơn giá đang bán hiện hành ({currentSellingPrice.ToString(CultureInfo.InvariantCulture)}đ) của biến thể ID {variant.VariantId}!",
                    "ERR_PROMO_PRICE_INVALID");
            }

            validated.Add((variant, item.PromoPrice.Value));
        }

        var initialStatus = string.IsNullOrWhiteSpace(request.Status)
            ? "UPCOMING"
            : request.Status.Trim().ToUpperInvariant();
        if (!ValidStatuses.Contains(initialStatus))
        {
            throw AppException.BadRequest($"Trạng thái chiến dịch không hợp lệ: {initialStatus}", "INVALID_REQUEST");
        }

        if (!string.Equals(initialStatus, "ENDED", StringComparison.OrdinalIgnoreCase))
        {
            await ValidateNoOverlappingPromotionAsync(validated.Select(x => x.Variant).ToList(), startAt, endAt, null, ct);
        }

        var promotion = new PromotionEntity
        {
            PromotionName = request.Name!.Trim(),
            Description = request.Description,
            StartDate = startAt,
            EndDate = endAt,
            Status = initialStatus,
            IsActive = initialStatus is not ("PAUSED" or "ENDED"),
            CreatedByUserId = adminUserId,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.Promotions.Add(promotion);
        await _db.SaveChangesAsync(ct);

        foreach (var (variant, promoPrice) in validated)
        {
            _db.PromotionVariants.Add(new PromotionVariantEntity
            {
                PromotionId = promotion.PromotionId,
                VariantId = variant.VariantId,
                PromotionalPrice = promoPrice,
                CreatedAt = now
            });
        }

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = adminUserId,
            Action = "CREATE_PROMOTION",
            EntityName = "Promotions",
            EntityId = promotion.PromotionId.ToString(CultureInfo.InvariantCulture),
            NewValue = $"Tạo mới chiến dịch: {promotion.PromotionName} kèm {validated.Count} biến thể",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        return new CreatePromotionResponseDto(
            promotion.PromotionId,
            promotion.PromotionName,
            validated.Count,
            promotion.Status,
            FormatIsoUtc(promotion.StartDate),
            FormatIsoUtc(promotion.EndDate),
            FormatIsoUtc(promotion.CreatedAt)!);
    }

    public async Task<UpdatePromotionStatusResponseDto> UpdatePromotionStatusAsync(
        long adminUserId, long id, UpdatePromotionStatusRequest request, CancellationToken ct)
    {
        var promotion = await _db.Promotions.FirstOrDefaultAsync(p => p.PromotionId == id, ct)
            ?? throw AppException.NotFound($"Không tìm thấy chiến dịch khuyến mãi có ID {id}!", "ERR_PROMOTION_NOT_FOUND");

        var oldStatus = promotion.Status;
        var targetStatus = request.Status?.Trim().ToUpperInvariant() ?? string.Empty;
        if (!ValidStatuses.Contains(targetStatus))
        {
            throw AppException.BadRequest($"Trạng thái chiến dịch không hợp lệ: {targetStatus}", "INVALID_REQUEST");
        }

        var now = DateTime.UtcNow;
        if (targetStatus is "PAUSED" or "ENDED")
        {
            promotion.Status = targetStatus;
            promotion.IsActive = false;
        }
        else
        {
            if (promotion.EndDate.HasValue && promotion.EndDate.Value <= now)
            {
                throw AppException.BadRequest("Không thể kích hoạt chiến dịch đã qua thời gian kết thúc!", "INVALID_REQUEST");
            }

            if (targetStatus == "ACTIVE" && promotion.StartDate.HasValue && promotion.StartDate.Value > now)
            {
                promotion.StartDate = now;
            }

            var promoVariants = await _db.PromotionVariants
                .Include(pv => pv.Variant)
                    .ThenInclude(v => v.Product)
                .Where(pv => pv.PromotionId == id)
                .Select(pv => pv.Variant)
                .ToListAsync(ct);

            if (promoVariants.Count > 0 && promotion.StartDate.HasValue && promotion.EndDate.HasValue)
            {
                await ValidateNoOverlappingPromotionAsync(promoVariants, promotion.StartDate.Value, promotion.EndDate.Value, id, ct);
            }

            promotion.IsActive = true;
            promotion.Status = targetStatus;
            promotion.Status = promotion.ResolveStatus(now);
        }

        promotion.UpdatedAt = now;

        var reasonNote = !string.IsNullOrWhiteSpace(request.Reason) ? $" | Lý do: {request.Reason.Trim()}" : string.Empty;
        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = adminUserId,
            Action = "UPDATE_PROMOTION_STATUS",
            EntityName = "Promotions",
            EntityId = promotion.PromotionId.ToString(CultureInfo.InvariantCulture),
            OldValue = oldStatus,
            NewValue = promotion.Status + reasonNote,
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        return new UpdatePromotionStatusResponseDto(
            promotion.PromotionId,
            promotion.Status,
            FormatIsoUtc(promotion.UpdatedAt)!);
    }

    public async Task DeletePromotionAsync(long adminUserId, long id, CancellationToken ct)
    {
        var promotion = await _db.Promotions
            .Include(p => p.PromotionVariants)
            .FirstOrDefaultAsync(p => p.PromotionId == id, ct)
            ?? throw AppException.NotFound($"Không tìm thấy chiến dịch khuyến mãi có ID {id}!", "ERR_PROMOTION_NOT_FOUND");

        var promoName = promotion.PromotionName;
        if (promotion.PromotionVariants.Count > 0)
        {
            _db.PromotionVariants.RemoveRange(promotion.PromotionVariants);
        }
        _db.Promotions.Remove(promotion);

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = adminUserId,
            Action = "DELETE_PROMOTION",
            EntityName = "Promotions",
            EntityId = id.ToString(CultureInfo.InvariantCulture),
            OldValue = promoName,
            NewValue = "DELETED",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync(ct);
    }

    private async Task ValidateNoOverlappingPromotionAsync(
        List<ProductVariantEntity> variants, DateTime startAt, DateTime endAt, long? excludePromoId, CancellationToken ct)
    {
        if (variants.Count == 0) return;

        var variantIds = variants.Select(v => v.VariantId).Distinct().ToList();
        var productIds = variants.Select(v => v.ProductId).Distinct().ToList();
        var now = DateTime.UtcNow;

        var conflict = await _db.PromotionVariants
            .AsNoTracking()
            .Include(pv => pv.Promotion)
            .Include(pv => pv.Variant)
                .ThenInclude(v => v.Product)
            .Where(pv =>
                (excludePromoId == null || pv.PromotionId != excludePromoId.Value)
                && pv.Promotion.IsActive
                && pv.Promotion.Status != "PAUSED"
                && pv.Promotion.Status != "ENDED"
                && (pv.Promotion.EndDate == null || pv.Promotion.EndDate >= now)
                && (pv.Promotion.StartDate == null || pv.Promotion.StartDate < endAt)
                && (pv.Promotion.EndDate == null || pv.Promotion.EndDate > startAt)
                && (variantIds.Contains(pv.VariantId) || productIds.Contains(pv.Variant.ProductId)))
            .FirstOrDefaultAsync(ct);

        if (conflict is not null)
        {
            var prodName = conflict.Variant.Product?.Name ?? conflict.Variant.Sku;
            var endStr = conflict.Promotion.EndDate.HasValue
                ? FormatIsoUtc(conflict.Promotion.EndDate)
                : "không giới hạn";
            throw AppException.BadRequest(
                $"Sản phẩm '{prodName}' đang tham gia chiến dịch '{conflict.Promotion.PromotionName}' (kết thúc: {endStr}). Không thể cộng dồn 2 chiến dịch khuyến mãi cùng lúc!",
                "INVALID_REQUEST");
        }
    }

    private async Task<Dictionary<long, List<ActivePromotionVariantResponseDto>>> MapVariantsByPromotionIdsAsync(
        List<long> promoIds, CancellationToken ct)
    {
        if (promoIds.Count == 0) return [];

        var allPvs = await _db.PromotionVariants
            .AsNoTracking()
            .Include(pv => pv.Variant)
                .ThenInclude(v => v.Product)
            .Where(pv => promoIds.Contains(pv.PromotionId))
            .ToListAsync(ct);

        if (allPvs.Count == 0) return [];

        var variantIds = allPvs.Select(pv => pv.VariantId).Distinct().ToList();
        var availMap = await _db.Inventories
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, i => i.AvailableQty, ct);

        var result = new Dictionary<long, List<ActivePromotionVariantResponseDto>>();
        foreach (var pv in allPvs)
        {
            var v = pv.Variant;
            var listPrice = v.CompareAtPrice is > 0 ? v.CompareAtPrice.Value : (v.SalePrice > 0 ? v.SalePrice : v.ListPrice);
            var promoPrice = pv.PromotionalPrice > 0 ? pv.PromotionalPrice : listPrice;
            var discountPercent = listPrice > 0 && promoPrice < listPrice
                ? (int)Math.Round((listPrice - promoPrice) * 100m / listPrice, 0, MidpointRounding.AwayFromZero)
                : 0;

            var dto = new ActivePromotionVariantResponseDto(
                pv.PromoVariantId,
                v.VariantId,
                v.ProductId,
                v.Product.Name,
                v.Sku,
                v.Color,
                v.RomGb,
                listPrice,
                promoPrice,
                discountPercent,
                availMap.GetValueOrDefault(v.VariantId, 0));

            if (!result.TryGetValue(pv.PromotionId, out var list))
            {
                list = [];
                result[pv.PromotionId] = list;
            }
            list.Add(dto);
        }

        return result;
    }

    private static DateTime ParseIsoDateTime(string? text, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            throw AppException.BadRequest($"Trường {fieldName} không được để trống!", "INVALID_REQUEST");
        }

        if (DateTimeOffset.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var dto))
        {
            return dto.UtcDateTime;
        }

        if (DateTime.TryParse(text.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var dt))
        {
            return dt;
        }

        throw AppException.BadRequest($"Định dạng thời gian {fieldName} không hợp lệ!", "ERR_INVALID_DATE_FORMAT");
    }

    private static string FormatCreatedBy(UserEntity? user)
    {
        if (user is null || string.IsNullOrWhiteSpace(user.FullName)) return "Admin";
        return $"{user.FullName} ({user.Role})";
    }

    private static string? FormatIsoUtc(DateTime? dt) =>
        dt.HasValue ? DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc).ToString("O") : null;
}
