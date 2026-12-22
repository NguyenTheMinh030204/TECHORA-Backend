using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Techora.Shared.Caching;
using Techora.Shared.Notifications;
using Techora.Identity.Data;
using Techora.Identity.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;

namespace Techora.Identity.Services;

public interface IUsersService
{
    Task<UserProfileResponse> GetProfileAsync(long userId, CancellationToken ct = default);
    Task<ProfileUpdateOtpResponse> RequestProfileUpdateAsync(long userId, ProfileUpdateRequest request, CancellationToken ct = default);
    Task<UserProfileResponse> ConfirmProfileUpdateAsync(long userId, ProfileUpdateConfirmRequest request, CancellationToken ct = default);
    Task<ProfileUpdateOtpResponse> ResendProfileUpdateOtpAsync(long userId, ProfileResendOtpRequest request, CancellationToken ct = default);
    Task<UserProfileResponse> UpdateAvatarAsync(long userId, UpdateAvatarRequest request, CancellationToken ct = default);

    Task<List<UserAddressDto>> GetAddressesAsync(long userId, CancellationToken ct = default);
    Task<UserAddressDto> CreateAddressAsync(long userId, UserAddressRequest request, CancellationToken ct = default);
    Task<UserAddressDto> UpdateAddressAsync(long userId, long addressId, UserAddressRequest request, CancellationToken ct = default);
    Task<SetDefaultAddressResponse> SetDefaultAddressAsync(long userId, long addressId, CancellationToken ct = default);
    Task<DeleteAddressResponse> DeleteAddressAsync(long userId, long addressId, CancellationToken ct = default);

    Task<List<UserSearchHistoryItemDto>> GetSearchHistoryAsync(long userId, int limit = 8, CancellationToken ct = default);
    Task<List<UserSearchHistoryItemDto>> SaveSearchHistoryAsync(long userId, string keyword, CancellationToken ct = default);
    Task DeleteSearchHistoryItemAsync(long userId, long searchHistoryId, CancellationToken ct = default);
    Task ClearSearchHistoryAsync(long userId, CancellationToken ct = default);
}

public sealed class UsersService : IUsersService
{
    private const int MaxAddressesPerUser = 10;

    private readonly IIdentityDbContext _db;
    private readonly ICacheStore _cache;
    private readonly IOtpSender _otpSender;
    private readonly AuthOptions _authOptions;
    private readonly IMediaUrlResolver? _mediaUrlResolver;

    private sealed record ProfileUpdateOtpSession(
        long UserId,
        string FullName,
        string Phone,
        string Email,
        string TargetEmail,
        string OtpCode,
        int Attempts,
        DateTimeOffset CooldownUntil,
        DateTimeOffset ExpiresAt);

    public UsersService(
        IIdentityDbContext db,
        ICacheStore cache,
        IOtpSender otpSender,
        IOptions<AuthOptions> authOptions,
        IMediaUrlResolver? mediaUrlResolver = null)
    {
        _db = db;
        _cache = cache;
        _otpSender = otpSender;
        _authOptions = authOptions.Value;
        _mediaUrlResolver = mediaUrlResolver;
    }

    public async Task<UserProfileResponse> GetProfileAsync(long userId, CancellationToken ct = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Addresses)
            .FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy thông tin tài khoản.");

        return UserMapping.ToProfileResponse(user, user.Addresses);
    }

    public async Task<ProfileUpdateOtpResponse> RequestProfileUpdateAsync(long userId, ProfileUpdateRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        var email = request.Email.Trim().ToLowerInvariant();
        var phone = request.Phone.Trim();

        if (await _db.Users.AnyAsync(u => u.UserId != userId && u.Email.ToLower() == email, ct))
        {
            throw AppException.Conflict("Email này đã được sử dụng bởi tài khoản khác.");
        }

        if (await _db.Users.AnyAsync(u => u.UserId != userId && u.Phone == phone, ct))
        {
            throw AppException.Conflict("Số điện thoại này đã được sử dụng bởi tài khoản khác.");
        }

        var otp = UserMapping.GenerateSixDigitOtp();
        var sessionToken = Guid.NewGuid().ToString("N");
        // Nếu đổi email thì phải gửi OTP về địa chỉ mới để xác thực quyền sở hữu.
        var targetEmail = !string.Equals(email, user.Email, StringComparison.OrdinalIgnoreCase) ? email : user.Email;
        var now = DateTimeOffset.UtcNow;

        var session = new ProfileUpdateOtpSession(
            userId,
            request.FullName.Trim(),
            phone,
            email,
            targetEmail,
            otp,
            0,
            now.AddSeconds(_authOptions.OtpCooldownSeconds),
            now.AddSeconds(_authOptions.OtpTtlSeconds));

        await _cache.SetAsync(ProfileOtpKey(sessionToken), session, TimeSpan.FromSeconds(_authOptions.OtpTtlSeconds), ct);
        await _otpSender.SendEmailOtpAsync(targetEmail, "TECHORA - Xác nhận cập nhật hồ sơ", otp, ct);

        return new ProfileUpdateOtpResponse(
            sessionToken,
            UserMapping.MaskEmail(targetEmail),
            _authOptions.OtpTtlSeconds,
            _authOptions.OtpCooldownSeconds);
    }

    public async Task<UserProfileResponse> ConfirmProfileUpdateAsync(long userId, ProfileUpdateConfirmRequest request, CancellationToken ct = default)
    {
        var key = ProfileOtpKey(request.OtpSessionToken);
        var lockKey = $"techora:lock:{key}";
        var lockToken = Guid.NewGuid().ToString("N");
        if (!await _cache.TryAcquireLockAsync(lockKey, lockToken, TimeSpan.FromSeconds(5), ct))
        {
            throw AppException.TooManyRequests("Yêu cầu xác nhận hồ sơ đang được xử lý. Vui lòng thử lại.");
        }

        try
        {
            var session = await _cache.GetAsync<ProfileUpdateOtpSession>(key, ct)
                ?? throw AppException.BadRequest("Phiên xác thực OTP đã hết hạn hoặc không hợp lệ.");

            if (session.UserId != userId)
            {
                throw AppException.Forbidden("Phiên xác thực không thuộc về tài khoản hiện tại.");
            }

            if (!string.Equals(session.OtpCode, request.OtpCode.Trim(), StringComparison.Ordinal))
            {
                var nextAttempts = session.Attempts + 1;
                var remainingTtl = session.ExpiresAt - DateTimeOffset.UtcNow;
                if (nextAttempts >= _authOptions.OtpMaxAttempts || remainingTtl <= TimeSpan.Zero)
                {
                    await _cache.RemoveAsync(key, ct);
                    throw AppException.TooManyRequests("Nhập sai OTP quá số lần cho phép.");
                }
                await _cache.SetAsync(key, session with { Attempts = nextAttempts }, remainingTtl, ct);
                throw AppException.BadRequest("Mã xác thực OTP không chính xác.", "INVALID_OTP");
            }

            if (await _db.Users.AnyAsync(u => u.UserId != userId && u.Email.ToLower() == session.Email, ct))
            {
                throw AppException.Conflict("Email này đã được sử dụng bởi tài khoản khác.");
            }

            if (await _db.Users.AnyAsync(u => u.UserId != userId && u.Phone == session.Phone, ct))
            {
                throw AppException.Conflict("Số điện thoại này đã được sử dụng bởi tài khoản khác.");
            }

            await _cache.RemoveAsync(key, ct);

            var user = await _db.Users
                .Include(u => u.Addresses)
                .FirstOrDefaultAsync(u => u.UserId == userId, ct)
                ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

            var oldSnapshot = $"{user.FullName} | {user.Email} | {user.Phone}";
            user.FullName = session.FullName;
            user.Email = session.Email;
            user.Phone = session.Phone;

            _db.AuditLogs.Add(new AuditLogEntity
            {
                UserId = user.UserId,
                Action = "UPDATE_PROFILE",
                EntityName = "USER",
                EntityId = user.UserId.ToString(),
                OldValue = oldSnapshot,
                NewValue = $"{user.FullName} | {user.Email} | {user.Phone}"
            });

            await _db.SaveChangesAsync(ct);

            return UserMapping.ToProfileResponse(user, user.Addresses);
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, ct);
        }
    }

    public async Task<ProfileUpdateOtpResponse> ResendProfileUpdateOtpAsync(long userId, ProfileResendOtpRequest request, CancellationToken ct = default)
    {
        var key = ProfileOtpKey(request.OtpSessionToken);
        var session = await _cache.GetAsync<ProfileUpdateOtpSession>(key, ct)
            ?? throw AppException.BadRequest("Phiên xác thực OTP đã hết hạn.");

        if (session.UserId != userId)
        {
            throw AppException.Forbidden("Phiên xác thực không thuộc về tài khoản hiện tại.");
        }

        var remaining = (int)Math.Ceiling((session.CooldownUntil - DateTimeOffset.UtcNow).TotalSeconds);
        if (remaining > 0)
        {
            throw AppException.TooManyRequests($"Vui lòng chờ {remaining} giây trước khi gửi lại mã OTP.");
        }

        var otp = UserMapping.GenerateSixDigitOtp();
        var now = DateTimeOffset.UtcNow;
        var updated = session with
        {
            OtpCode = otp,
            Attempts = 0,
            CooldownUntil = now.AddSeconds(_authOptions.OtpCooldownSeconds),
            ExpiresAt = now.AddSeconds(_authOptions.OtpTtlSeconds)
        };
        await _cache.SetAsync(key, updated, TimeSpan.FromSeconds(_authOptions.OtpTtlSeconds), ct);
        await _otpSender.SendEmailOtpAsync(session.TargetEmail, "TECHORA - Mã OTP cập nhật hồ sơ mới", otp, ct);

        return new ProfileUpdateOtpResponse(
            request.OtpSessionToken,
            UserMapping.MaskEmail(session.TargetEmail),
            _authOptions.OtpTtlSeconds,
            _authOptions.OtpCooldownSeconds);
    }

    public async Task<UserProfileResponse> UpdateAvatarAsync(long userId, UpdateAvatarRequest request, CancellationToken ct = default)
    {
        var user = await _db.Users
            .Include(u => u.Addresses)
            .FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        if (request.Remove)
        {
            user.AvatarUrl = null;
        }
        else
        {
            if (_mediaUrlResolver is null)
            {
                throw AppException.BadRequest("Dịch vụ lưu trữ ảnh đại diện chưa được cấu hình.");
            }
            user.AvatarUrl = await _mediaUrlResolver.ResolveConfirmedUploadUrlAsync(
                request.UploadId ?? string.Empty, "AVATARS", ct);
        }

        user.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        return UserMapping.ToProfileResponse(user, user.Addresses);
    }

    public async Task<List<UserAddressDto>> GetAddressesAsync(long userId, CancellationToken ct = default)
    {
        var addresses = await _db.UserAddresses
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.AddressId)
            .ToListAsync(ct);

        return addresses.Select(UserMapping.ToAddressDto).ToList();
    }

    public async Task<UserAddressDto> CreateAddressAsync(long userId, UserAddressRequest request, CancellationToken ct = default)
    {
        var existing = await _db.UserAddresses.Where(a => a.UserId == userId).ToListAsync(ct);
        if (existing.Count >= MaxAddressesPerUser)
        {
            throw AppException.BadRequest($"Bạn chỉ có thể lưu tối đa {MaxAddressesPerUser} địa chỉ giao hàng.");
        }

        var shouldBeDefault = request.IsDefault == true || existing.Count == 0;
        if (shouldBeDefault)
        {
            foreach (var addr in existing.Where(a => a.IsDefault))
            {
                addr.IsDefault = false;
            }
        }

        var entity = new UserAddressEntity
        {
            UserId = userId,
            RecipientName = request.RecipientName.Trim(),
            Phone = request.Phone.Trim(),
            ProvinceCode = request.ProvinceCode?.Trim(),
            ProvinceName = (request.ProvinceName ?? request.Province)?.Trim(),
            WardCode = request.WardCode?.Trim(),
            WardName = (request.WardName ?? request.Ward)?.Trim(),
            StreetDetail = request.StreetDetail?.Trim(),
            AddressLine = UserMapping.BuildAddressLine(request),
            IsDefault = shouldBeDefault
        };

        _db.UserAddresses.Add(entity);
        await _db.SaveChangesAsync(ct);
        return UserMapping.ToAddressDto(entity);
    }

    public async Task<UserAddressDto> UpdateAddressAsync(long userId, long addressId, UserAddressRequest request, CancellationToken ct = default)
    {
        var addr = await _db.UserAddresses.FirstOrDefaultAsync(a => a.AddressId == addressId && a.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy địa chỉ nhận hàng.");

        if (request.IsDefault == true && !addr.IsDefault)
        {
            var others = await _db.UserAddresses.Where(a => a.UserId == userId && a.AddressId != addressId && a.IsDefault).ToListAsync(ct);
            foreach (var other in others) other.IsDefault = false;
            addr.IsDefault = true;
        }

        addr.RecipientName = request.RecipientName.Trim();
        addr.Phone = request.Phone.Trim();
        addr.ProvinceCode = request.ProvinceCode?.Trim();
        addr.ProvinceName = (request.ProvinceName ?? request.Province)?.Trim();
        addr.WardCode = request.WardCode?.Trim();
        addr.WardName = (request.WardName ?? request.Ward)?.Trim();
        addr.StreetDetail = request.StreetDetail?.Trim();
        addr.AddressLine = UserMapping.BuildAddressLine(request);

        await _db.SaveChangesAsync(ct);
        return UserMapping.ToAddressDto(addr);
    }

    public async Task<SetDefaultAddressResponse> SetDefaultAddressAsync(long userId, long addressId, CancellationToken ct = default)
    {
        var addresses = await _db.UserAddresses.Where(a => a.UserId == userId).ToListAsync(ct);
        var target = addresses.FirstOrDefault(a => a.AddressId == addressId)
            ?? throw AppException.NotFound("Không tìm thấy địa chỉ nhận hàng.");

        foreach (var a in addresses)
        {
            a.IsDefault = a.AddressId == addressId;
        }

        await _db.SaveChangesAsync(ct);
        return new SetDefaultAddressResponse(target.AddressId, true);
    }

    public async Task<DeleteAddressResponse> DeleteAddressAsync(long userId, long addressId, CancellationToken ct = default)
    {
        var addr = await _db.UserAddresses.FirstOrDefaultAsync(a => a.AddressId == addressId && a.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy địa chỉ nhận hàng.");

        var wasDefault = addr.IsDefault;
        _db.UserAddresses.Remove(addr);
        await _db.SaveChangesAsync(ct);

        if (wasDefault)
        {
            var nextDefault = await _db.UserAddresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.AddressId)
                .FirstOrDefaultAsync(ct);
            if (nextDefault is not null)
            {
                nextDefault.IsDefault = true;
                await _db.SaveChangesAsync(ct);
            }
        }

        return new DeleteAddressResponse(addressId);
    }

    public async Task<List<UserSearchHistoryItemDto>> GetSearchHistoryAsync(
        long userId, int limit = 8, CancellationToken ct = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 20);
        return await _db.UserSearchHistories
            .AsNoTracking()
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.SearchedAt)
            .ThenByDescending(h => h.SearchHistoryId)
            .Take(safeLimit)
            .Select(h => new UserSearchHistoryItemDto(
                h.SearchHistoryId,
                h.Keyword,
                DateTime.SpecifyKind(h.SearchedAt, DateTimeKind.Utc).ToString("O")))
            .ToListAsync(ct);
    }

    public async Task<List<UserSearchHistoryItemDto>> SaveSearchHistoryAsync(
        long userId, string keyword, CancellationToken ct = default)
    {
        var trimmed = (keyword ?? string.Empty).Trim();
        if (trimmed.Length == 0)
        {
            return await GetSearchHistoryAsync(userId, 8, ct);
        }

        if (trimmed.Length > 120)
        {
            trimmed = trimmed[..120];
        }

        var normalized = trimmed.ToLowerInvariant();
        var now = DateTime.UtcNow;

        var existing = await _db.UserSearchHistories
            .FirstOrDefaultAsync(h => h.UserId == userId && h.NormalizedKeyword == normalized, ct);

        if (existing is not null)
        {
            existing.Keyword = trimmed;
            existing.SearchedAt = now;
        }
        else
        {
            _db.UserSearchHistories.Add(new UserSearchHistoryEntity
            {
                UserId = userId,
                Keyword = trimmed,
                NormalizedKeyword = normalized,
                SearchedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);

        // Keep at most 10 recent entries per user.
        var overflow = await _db.UserSearchHistories
            .Where(h => h.UserId == userId)
            .OrderByDescending(h => h.SearchedAt)
            .ThenByDescending(h => h.SearchHistoryId)
            .Skip(10)
            .ToListAsync(ct);

        if (overflow.Count > 0)
        {
            _db.UserSearchHistories.RemoveRange(overflow);
            await _db.SaveChangesAsync(ct);
        }

        return await GetSearchHistoryAsync(userId, 8, ct);
    }

    public async Task DeleteSearchHistoryItemAsync(long userId, long searchHistoryId, CancellationToken ct = default)
    {
        var item = await _db.UserSearchHistories
            .FirstOrDefaultAsync(h => h.SearchHistoryId == searchHistoryId && h.UserId == userId, ct);

        if (item is not null)
        {
            _db.UserSearchHistories.Remove(item);
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task ClearSearchHistoryAsync(long userId, CancellationToken ct = default)
    {
        var items = await _db.UserSearchHistories
            .Where(h => h.UserId == userId)
            .ToListAsync(ct);

        if (items.Count > 0)
        {
            _db.UserSearchHistories.RemoveRange(items);
            await _db.SaveChangesAsync(ct);
        }
    }

    private static string ProfileOtpKey(string token) => $"techora:otp:profile:{token}";
}
