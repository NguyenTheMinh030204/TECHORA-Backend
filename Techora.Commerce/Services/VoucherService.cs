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

public interface IVoucherService
{
    Task<List<ValidVoucherResponseDto>> GetValidVouchersAsync(decimal? minOrderValue, CancellationToken ct);
    Task<ApplyVoucherResponseDto> ApplyVoucherAsync(ApplyVoucherRequest request, CancellationToken ct);
    Task<PageResponse<AdminVoucherItemResponseDto>> GetAdminVouchersAsync(
        int page, int size, string? keyword, string? status, CancellationToken ct);
    Task<CreateVoucherResponseDto> CreateVoucherAsync(long adminUserId, CreateVoucherRequest request, CancellationToken ct);
    Task<ToggleVoucherResponseDto> ToggleVoucherAsync(long adminUserId, long id, CancellationToken ct);
    Task<bool> TryIncrementUsageAsync(long voucherId, DateTime now, CancellationToken ct = default);
    Task DecrementUsageIfPossibleAsync(long voucherId, DateTime now, CancellationToken ct = default);
}

public sealed class VoucherService : IVoucherService
{
    private static readonly SemaphoreSlim InMemoryVoucherLock = new(1, 1);
    private readonly ICommerceDbContext _db;

    public VoucherService(ICommerceDbContext db) => _db = db;

    public async Task<List<ValidVoucherResponseDto>> GetValidVouchersAsync(decimal? minOrderValue, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var vouchers = await _db.Vouchers
            .AsNoTracking()
            .Where(v => v.IsActive
                && (v.StartDate == null || v.StartDate <= now)
                && (v.EndDate == null || v.EndDate > now)
                && (v.UsageLimit == null || v.UsedCount < v.UsageLimit))
            .OrderByDescending(v => v.CreatedAt)
            .ToListAsync(ct);

        var result = new List<ValidVoucherResponseDto>(vouchers.Count);
        foreach (var v in vouchers)
        {
            if (minOrderValue.HasValue && v.MinOrderValue.HasValue && minOrderValue.Value < v.MinOrderValue.Value)
            {
                continue;
            }

            int? remaining = v.UsageLimit.HasValue ? Math.Max(0, v.UsageLimit.Value - v.UsedCount) : null;
            result.Add(new ValidVoucherResponseDto(
                v.VoucherId,
                v.VoucherCode,
                v.VoucherName,
                NormalizeDiscountType(v.DiscountType),
                v.DiscountValue,
                v.MaxDiscountAmount,
                v.MinOrderValue,
                v.UsageLimit,
                v.UsedCount,
                remaining,
                FormatIsoUtc(v.StartDate),
                FormatIsoUtc(v.EndDate)));
        }

        return result;
    }

    public async Task<ApplyVoucherResponseDto> ApplyVoucherAsync(ApplyVoucherRequest request, CancellationToken ct)
    {
        var code = request.Code!.Trim();
        var upperCode = code.ToUpperInvariant();

        var voucher = await _db.Vouchers
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.VoucherCode.ToUpper() == upperCode, ct)
            ?? throw AppException.NotFound(
                $"Mã giảm giá '{code}' không tồn tại trên hệ thống!",
                "ERR_VOUCHER_NOT_FOUND");

        if (!voucher.IsActive)
        {
            throw AppException.BadRequest(
                $"Mã giảm giá '{code}' đang tạm thời bị khóa hoặc ngừng kích hoạt!",
                "ERR_VOUCHER_EXPIRED");
        }

        var now = DateTime.UtcNow;
        if (voucher.StartDate.HasValue && now < voucher.StartDate.Value)
        {
            throw AppException.BadRequest(
                $"Mã giảm giá '{code}' chưa đến thời gian có hiệu lực!",
                "ERR_VOUCHER_EXPIRED");
        }

        if (voucher.EndDate.HasValue && now >= voucher.EndDate.Value)
        {
            throw AppException.BadRequest(
                $"Mã giảm giá '{code}' đã hết hạn sử dụng!",
                "ERR_VOUCHER_EXPIRED");
        }

        if (voucher.UsageLimit.HasValue && voucher.UsedCount >= voucher.UsageLimit.Value)
        {
            throw AppException.BadRequest(
                $"Mã giảm giá '{code}' đã hết lượt sử dụng trên toàn hệ thống!",
                "ERR_VOUCHER_LIMIT_REACHED");
        }

        var subtotal = request.Subtotal!.Value;
        if (voucher.MinOrderValue.HasValue && subtotal < voucher.MinOrderValue.Value)
        {
            var formatted = voucher.MinOrderValue.Value.ToString("#,##0", CultureInfo.InvariantCulture) + "đ";
            throw AppException.BadRequest(
                $"Đơn hàng chưa đạt giá trị tối thiểu {formatted} để áp dụng mã {voucher.VoucherCode}!",
                "ERR_VOUCHER_MIN_ORDER");
        }

        var type = NormalizeDiscountType(voucher.DiscountType);
        decimal discountAmount;
        if (type == "PERCENT")
        {
            discountAmount = Math.Round(subtotal * voucher.DiscountValue / 100m, 0, MidpointRounding.AwayFromZero);
            if (voucher.MaxDiscountAmount is > 0)
            {
                discountAmount = Math.Min(discountAmount, voucher.MaxDiscountAmount.Value);
            }
            discountAmount = Math.Min(discountAmount, subtotal);
        }
        else
        {
            discountAmount = Math.Min(voucher.DiscountValue, subtotal);
        }

        var finalSubtotal = Math.Max(0m, subtotal - discountAmount);

        return new ApplyVoucherResponseDto(
            voucher.VoucherId,
            voucher.VoucherCode,
            type,
            voucher.DiscountValue,
            discountAmount,
            subtotal,
            finalSubtotal);
    }

    public async Task<PageResponse<AdminVoucherItemResponseDto>> GetAdminVouchersAsync(
        int page, int size, string? keyword, string? status, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Vouchers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLowerInvariant();
            query = query.Where(v =>
                v.VoucherCode.ToLower().Contains(kw)
                || v.VoucherName.ToLower().Contains(kw));
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            if (status.Equals("ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(v => v.IsActive);
            }
            else if (status.Equals("INACTIVE", StringComparison.OrdinalIgnoreCase)
                || status.Equals("PAUSED", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(v => !v.IsActive);
            }
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(v => v.CreatedAt)
            .ThenByDescending(v => v.VoucherId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var items = rows.Select(v => new AdminVoucherItemResponseDto(
            v.VoucherId,
            v.VoucherCode,
            v.VoucherName,
            NormalizeDiscountType(v.DiscountType),
            v.DiscountValue,
            v.MaxDiscountAmount,
            v.MinOrderValue,
            v.UsageLimit,
            v.UsedCount,
            FormatIsoUtc(v.StartDate),
            FormatIsoUtc(v.EndDate),
            v.IsActive)).ToList();

        return PageResponse<AdminVoucherItemResponseDto>.Of(items, safePage, safeSize, total);
    }

    public async Task<CreateVoucherResponseDto> CreateVoucherAsync(
        long adminUserId, CreateVoucherRequest request, CancellationToken ct)
    {
        var code = request.Code!.Trim().ToUpperInvariant();
        var exists = await _db.Vouchers
            .AsNoTracking()
            .AnyAsync(v => v.VoucherCode.ToUpper() == code, ct);
        if (exists)
        {
            throw AppException.Conflict($"Mã voucher '{code}' đã tồn tại trên hệ thống!", "ERR_VOUCHER_DUPLICATE_CODE");
        }

        var now = DateTime.UtcNow;
        var startAt = string.IsNullOrWhiteSpace(request.StartAt)
            ? now
            : ParseIsoDateTime(request.StartAt, "startAt");
        var expiredAt = ParseIsoDateTime(request.ExpiredAt, "expiredAt");

        if (startAt < now.AddMinutes(-2))
        {
            throw AppException.BadRequest("Thời gian bắt đầu (startAt) không được ở trong quá khứ!", "INVALID_REQUEST");
        }
        if (expiredAt <= now)
        {
            throw AppException.BadRequest("Thời gian hết hạn (expiredAt) phải ở trong tương lai!", "INVALID_REQUEST");
        }
        if (startAt >= expiredAt)
        {
            throw AppException.BadRequest("Thời gian bắt đầu (startAt) phải trước thời gian hết hạn (expiredAt)!", "INVALID_REQUEST");
        }

        var type = NormalizeDiscountType(request.DiscountType);
        if (type is not ("FIXED" or "PERCENT"))
        {
            throw AppException.BadRequest("Loại giảm giá không hợp lệ (chỉ chấp nhận FIXED hoặc PERCENT)!", "INVALID_REQUEST");
        }

        if (request.DiscountValue is null or <= 0)
        {
            throw AppException.BadRequest("Mức giảm giá phải lớn hơn 0!", "INVALID_REQUEST");
        }
        if (type == "PERCENT" && request.DiscountValue.Value > 100m)
        {
            throw AppException.BadRequest("Mức giảm theo phần trăm (PERCENT) phải nằm trong khoảng từ 1% đến 100%!", "INVALID_REQUEST");
        }
        if (request.MaxDiscount is < 0)
        {
            throw AppException.BadRequest("Giảm tối đa không được nhỏ hơn 0!", "INVALID_REQUEST");
        }
        if (request.MinOrderValue is < 0)
        {
            throw AppException.BadRequest("Giá trị đơn tối thiểu không được nhỏ hơn 0!", "INVALID_REQUEST");
        }

        var voucher = new VoucherEntity
        {
            VoucherCode = code,
            VoucherName = !string.IsNullOrWhiteSpace(request.VoucherName) ? request.VoucherName.Trim() : $"Voucher {code}",
            DiscountType = type,
            DiscountValue = request.DiscountValue.Value,
            MaxDiscountAmount = type == "PERCENT" ? request.MaxDiscount : null,
            MinOrderValue = request.MinOrderValue,
            UsageLimit = request.UsageLimit,
            UsedCount = 0,
            StartDate = startAt,
            EndDate = expiredAt,
            IsActive = request.IsActive ?? true,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Vouchers.Add(voucher);
        await _db.SaveChangesAsync(ct);

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = adminUserId,
            Action = "CREATE_VOUCHER",
            EntityName = "Vouchers",
            EntityId = voucher.VoucherId.ToString(CultureInfo.InvariantCulture),
            NewValue = $"Khởi tạo mã voucher mới: {voucher.VoucherCode}",
            CreatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        return new CreateVoucherResponseDto(
            voucher.VoucherId,
            voucher.VoucherCode,
            voucher.VoucherName,
            voucher.DiscountType,
            voucher.DiscountValue,
            voucher.MaxDiscountAmount,
            voucher.MinOrderValue,
            voucher.UsageLimit,
            FormatIsoUtc(voucher.StartDate),
            FormatIsoUtc(voucher.EndDate),
            voucher.IsActive,
            FormatIsoUtc(voucher.CreatedAt)!);
    }

    public async Task<ToggleVoucherResponseDto> ToggleVoucherAsync(long adminUserId, long id, CancellationToken ct)
    {
        var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.VoucherId == id, ct)
            ?? throw AppException.NotFound($"Không tìm thấy voucher có ID {id}!", "ERR_VOUCHER_NOT_FOUND");

        var oldActive = voucher.IsActive;
        var now = DateTime.UtcNow;
        voucher.IsActive = !oldActive;
        voucher.UpdatedAt = now;

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = adminUserId,
            Action = "TOGGLE_VOUCHER",
            EntityName = "Vouchers",
            EntityId = voucher.VoucherId.ToString(CultureInfo.InvariantCulture),
            OldValue = $"isActive: {oldActive}",
            NewValue = $"isActive: {voucher.IsActive}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        return new ToggleVoucherResponseDto(
            voucher.VoucherId,
            voucher.VoucherCode,
            voucher.IsActive,
            FormatIsoUtc(voucher.UpdatedAt)!);
    }

    public async Task<bool> TryIncrementUsageAsync(long voucherId, DateTime now, CancellationToken ct = default)
    {
        if (_db.Database.IsRelational())
        {
            // Cộng lượt dùng nguyên tử ngay tại DB để chặn đặt hàng đồng thời vượt UsageLimit.
            var updated = await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE vouchers
                 SET used_count = used_count + 1, updated_at = {now}
                 WHERE voucher_id = {voucherId}
                   AND is_active = 1
                   AND (start_date IS NULL OR start_date <= {now})
                   AND (end_date IS NULL OR end_date > {now})
                   AND (usage_limit IS NULL OR used_count < usage_limit)
                 """, ct);
            return updated > 0;
        }

        await InMemoryVoucherLock.WaitAsync(ct);
        try
        {
            var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.VoucherId == voucherId, ct);
            if (voucher is null
                || !voucher.IsActive
                || (voucher.StartDate.HasValue && now < voucher.StartDate.Value)
                || (voucher.EndDate.HasValue && now >= voucher.EndDate.Value)
                || (voucher.UsageLimit.HasValue && voucher.UsedCount >= voucher.UsageLimit.Value))
            {
                return false;
            }

            voucher.UsedCount++;
            voucher.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
            return true;
        }
        finally
        {
            InMemoryVoucherLock.Release();
        }
    }

    public async Task DecrementUsageIfPossibleAsync(long voucherId, DateTime now, CancellationToken ct = default)
    {
        if (_db.Database.IsRelational())
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"""
                 UPDATE vouchers
                 SET used_count = GREATEST(0, used_count - 1), updated_at = {now}
                 WHERE voucher_id = {voucherId} AND used_count > 0
                 """, ct);
            return;
        }

        await InMemoryVoucherLock.WaitAsync(ct);
        try
        {
            var voucher = await _db.Vouchers.FirstOrDefaultAsync(v => v.VoucherId == voucherId, ct);
            if (voucher is not null && voucher.UsedCount > 0)
            {
                voucher.UsedCount--;
                voucher.UpdatedAt = now;
                await _db.SaveChangesAsync(ct);
            }
        }
        finally
        {
            InMemoryVoucherLock.Release();
        }
    }

    private static string NormalizeDiscountType(string? rawType)
    {
        if (string.IsNullOrWhiteSpace(rawType)) return "FIXED";
        var upper = rawType.Trim().ToUpperInvariant();
        return upper switch
        {
            "PERCENT" or "PERCENTAGE" => "PERCENT",
            "FIXED" or "FIXED_AMOUNT" or "AMOUNT" => "FIXED",
            _ => upper
        };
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

    private static string? FormatIsoUtc(DateTime? dt) =>
        dt.HasValue ? DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc).ToString("O") : null;
}
