using System.IdentityModel.Tokens.Jwt;
using Google.Apis.Auth;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Techora.Shared.Caching;
using Techora.Shared.Notifications;
using Techora.Identity.Data;
using Techora.Identity.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Identity.Services;

public interface IAuthenticationService
{
    Task<LoginInitiateResponse> InitiateLoginAsync(LoginInitiateRequest request, CancellationToken ct = default);
    Task<TokenSessionResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct = default);
    Task<TokenSessionResponse> VerifyLoginOtpAsync(LoginVerifyOtpRequest request, CancellationToken ct = default);
    Task<OtpCooldownResponse> ResendLoginOtpAsync(LoginResendOtpRequest request, CancellationToken ct = default);

    Task<RegisterInitiateResponse> InitiateRegisterAsync(RegisterInitiateRequest request, CancellationToken ct = default);
    Task<TokenSessionResponse> VerifyRegisterOtpAsync(RegisterVerifyOtpRequest request, CancellationToken ct = default);
    Task<OtpCooldownResponse> ResendRegisterOtpAsync(RegisterResendOtpRequest request, CancellationToken ct = default);

    Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task<OtpCooldownResponse> ResendForgotOtpAsync(ForgotResendOtpRequest request, CancellationToken ct = default);

    Task<RefreshTokenResponse> RefreshTokenAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string? accessJti, DateTimeOffset? accessExp, string? refreshToken, CancellationToken ct = default);
    Task<UserMeResponse> GetCurrentUserAsync(long userId, CancellationToken ct = default);
    Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default);
}

public sealed class AuthenticationService : IAuthenticationService
{
    private readonly IIdentityDbContext _db;
    private readonly IJwtTokenService _jwt;
    private readonly ICacheStore _cache;
    private readonly IOtpSender _otpSender;
    private readonly AuthOptions _authOptions;

    private sealed record LoginOtpSession(long UserId, string Channel, string Target, string OtpCode, int Attempts, DateTimeOffset CooldownUntil, DateTimeOffset ExpiresAt);
    private sealed record RegisterOtpSession(string FullName, string Email, string Phone, string PasswordHash, string OtpCode, int Attempts, DateTimeOffset CooldownUntil, DateTimeOffset ExpiresAt);
    private sealed record ForgotOtpSession(long UserId, string Channel, string Target, string OtpCode, int Attempts, DateTimeOffset CooldownUntil, DateTimeOffset ExpiresAt);

    public AuthenticationService(
        IIdentityDbContext db,
        IJwtTokenService jwt,
        ICacheStore cache,
        IOtpSender otpSender,
        IOptions<AuthOptions> authOptions)
    {
        _db = db;
        _jwt = jwt;
        _cache = cache;
        _otpSender = otpSender;
        _authOptions = authOptions.Value;
    }

    public async Task<LoginInitiateResponse> InitiateLoginAsync(LoginInitiateRequest request, CancellationToken ct = default)
    {
        var identity = request.Identity.Trim();
        var normalizedEmail = identity.ToLowerInvariant();

        var user = await _db.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail || u.Phone == identity, ct);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw AppException.Unauthorized("Thông tin đăng nhập hoặc mật khẩu không chính xác.", "INVALID_CREDENTIALS");
        }

        if (user.Status == UserStatus.LOCKED)
        {
            throw AppException.Forbidden(
                "Tài khoản của bạn đã bị khóa.",
                "ACCOUNT_LOCKED",
                user.LockReason ?? "Vi phạm chính sách hệ thống TECHORA.");
        }

        if (!_authOptions.LoginOtpRequired)
        {
            var tokens = await _jwt.IssueTokenPairAsync(user, ct);
            return new LoginInitiateResponse
            {
                OtpRequired = false,
                User = UserMapping.ToAuthDto(user),
                TokenType = "Bearer",
                AccessToken = tokens.AccessToken,
                RefreshToken = tokens.RefreshToken,
                ExpiresIn = tokens.AccessExpiresIn
            };
        }

        var useSms = UserMapping.IsPhone(identity) && !string.IsNullOrWhiteSpace(user.Phone);
        var channel = useSms ? "PHONE" : "EMAIL";
        var target = useSms ? user.Phone! : user.Email;
        var otp = UserMapping.GenerateSixDigitOtp();
        var sessionToken = Guid.NewGuid().ToString("N");

        var now = DateTimeOffset.UtcNow;
        var session = new LoginOtpSession(
            user.UserId,
            channel,
            target,
            otp,
            0,
            now.AddSeconds(_authOptions.OtpCooldownSeconds),
            now.AddSeconds(_authOptions.OtpTtlSeconds));

        await _cache.SetAsync(LoginOtpKey(sessionToken), session, TimeSpan.FromSeconds(_authOptions.OtpTtlSeconds), ct);
        await DispatchOtpAsync(channel, target, "TECHORA - Mã OTP đăng nhập", otp, ct);

        return new LoginInitiateResponse
        {
            OtpRequired = true,
            Channel = channel,
            TargetMasked = useSms ? UserMapping.MaskPhone(target) : UserMapping.MaskEmail(target),
            SessionToken = sessionToken,
            ExpiresInSeconds = _authOptions.OtpTtlSeconds,
            CooldownSeconds = _authOptions.OtpCooldownSeconds
        };
    }

    public async Task<TokenSessionResponse> VerifyLoginOtpAsync(LoginVerifyOtpRequest request, CancellationToken ct = default)
    {
        var key = LoginOtpKey(request.SessionToken);
        var lockToken = Guid.NewGuid().ToString("N");
        var lockKey = $"techora:lock:{key}";
        if (!await _cache.TryAcquireLockAsync(lockKey, lockToken, TimeSpan.FromSeconds(5), ct))
        {
            throw AppException.TooManyRequests("Yêu cầu xác thực OTP đang được xử lý. Vui lòng thử lại.");
        }

        try
        {
            var session = await _cache.GetAsync<LoginOtpSession>(key, ct)
                ?? throw AppException.BadRequest("Phiên xác thực OTP đã hết hạn hoặc không hợp lệ.", "OTP_EXPIRED");

            if (!string.Equals(session.OtpCode, request.OtpCode.Trim(), StringComparison.Ordinal))
            {
                await HandleInvalidOtpAttemptAsync(
                    key,
                    session.Attempts + 1,
                    session.ExpiresAt,
                    next => session with { Attempts = next },
                    "Bạn đã nhập sai mã OTP quá số lần cho phép. Vui lòng đăng nhập lại.",
                    ct);
            }

            await _cache.RemoveAsync(key, ct);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == session.UserId, ct)
                ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

            if (user.Status == UserStatus.LOCKED)
            {
                throw AppException.Forbidden("Tài khoản của bạn đã bị khóa.", "ACCOUNT_LOCKED", user.LockReason);
            }

            var tokens = await _jwt.IssueTokenPairAsync(user, ct);
            return new TokenSessionResponse
            {
                User = UserMapping.ToAuthDto(user),
                TokenType = "Bearer",
                AccessToken = tokens.AccessToken,
                RefreshToken = tokens.RefreshToken,
                ExpiresIn = tokens.AccessExpiresIn
            };
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, ct);
        }
    }

    public async Task<OtpCooldownResponse> ResendLoginOtpAsync(LoginResendOtpRequest request, CancellationToken ct = default)
    {
        var key = LoginOtpKey(request.SessionToken);
        var session = await _cache.GetAsync<LoginOtpSession>(key, ct)
            ?? throw AppException.BadRequest("Phiên OTP đã hết hạn. Vui lòng đăng nhập lại.");

        EnsureCooldownElapsed(session.CooldownUntil);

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
        await DispatchOtpAsync(session.Channel, session.Target, "TECHORA - Mã OTP đăng nhập mới", otp, ct);

        return new OtpCooldownResponse(_authOptions.OtpCooldownSeconds, _authOptions.OtpTtlSeconds);
    }

    public async Task<RegisterInitiateResponse> InitiateRegisterAsync(RegisterInitiateRequest request, CancellationToken ct = default)
    {
        if (!string.Equals(request.Password, request.ConfirmPassword, StringComparison.Ordinal))
        {
            throw AppException.BadRequest("Mật khẩu xác nhận không khớp.");
        }

        UserMapping.ValidatePasswordPolicy(request.Password);

        var email = request.Email.Trim().ToLowerInvariant();
        var phone = request.Phone.Trim();

        if (await _db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
        {
            throw AppException.Conflict("Email này đã được đăng ký trong hệ thống.", "EMAIL_EXISTS");
        }

        if (await _db.Users.AnyAsync(u => u.Phone == phone, ct))
        {
            throw AppException.Conflict("Số điện thoại này đã được đăng ký trong hệ thống.", "PHONE_EXISTS");
        }

        var otp = UserMapping.GenerateSixDigitOtp();
        var regToken = Guid.NewGuid().ToString("N");
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);

        var now = DateTimeOffset.UtcNow;
        var session = new RegisterOtpSession(
            request.FullName.Trim(),
            email,
            phone,
            passwordHash,
            otp,
            0,
            now.AddSeconds(_authOptions.OtpCooldownSeconds),
            now.AddSeconds(_authOptions.OtpTtlSeconds));

        await _cache.SetAsync(RegisterOtpKey(regToken), session, TimeSpan.FromSeconds(_authOptions.OtpTtlSeconds), ct);
        await _otpSender.SendEmailOtpAsync(email, "TECHORA - Xác thực đăng ký tài khoản", otp, ct);

        return new RegisterInitiateResponse(
            "EMAIL",
            UserMapping.MaskEmail(email),
            regToken,
            _authOptions.OtpTtlSeconds,
            _authOptions.OtpCooldownSeconds);
    }

    public async Task<TokenSessionResponse> VerifyRegisterOtpAsync(RegisterVerifyOtpRequest request, CancellationToken ct = default)
    {
        var key = RegisterOtpKey(request.RegistrationToken);
        var lockToken = Guid.NewGuid().ToString("N");
        var lockKey = $"techora:lock:{key}";
        if (!await _cache.TryAcquireLockAsync(lockKey, lockToken, TimeSpan.FromSeconds(5), ct))
        {
            throw AppException.TooManyRequests("Yêu cầu xác thực đăng ký đang được xử lý. Vui lòng thử lại.");
        }

        try
        {
            var session = await _cache.GetAsync<RegisterOtpSession>(key, ct)
                ?? throw AppException.BadRequest("Phiên đăng ký đã hết hạn hoặc không hợp lệ.", "OTP_EXPIRED");

            if (!string.Equals(session.OtpCode, request.OtpCode.Trim(), StringComparison.Ordinal))
            {
                await HandleInvalidOtpAttemptAsync(
                    key,
                    session.Attempts + 1,
                    session.ExpiresAt,
                    next => session with { Attempts = next },
                    "Nhập sai OTP quá số lần cho phép. Vui lòng đăng ký lại.",
                    ct);
            }

            if (await _db.Users.AnyAsync(u => u.Email.ToLower() == session.Email || u.Phone == session.Phone, ct))
            {
                throw AppException.Conflict("Email hoặc số điện thoại đã tồn tại.");
            }

            // Xóa phiên OTP trước khi ghi DB để tránh tạo trùng user nếu hai request lọt qua cùng lúc.
            await _cache.RemoveAsync(key, ct);

            var user = new UserEntity
            {
                Role = UserRole.CUSTOMER,
                FullName = session.FullName,
                Email = session.Email,
                Phone = session.Phone,
                PasswordHash = session.PasswordHash,
                Status = UserStatus.ACTIVE,
                TokenVersion = 0
            };

            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);

            var tokens = await _jwt.IssueTokenPairAsync(user, ct);
            return new TokenSessionResponse
            {
                User = UserMapping.ToAuthDto(user),
                TokenType = "Bearer",
                AccessToken = tokens.AccessToken,
                RefreshToken = tokens.RefreshToken,
                ExpiresIn = tokens.AccessExpiresIn
            };
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, ct);
        }
    }

    public async Task<OtpCooldownResponse> ResendRegisterOtpAsync(RegisterResendOtpRequest request, CancellationToken ct = default)
    {
        var key = RegisterOtpKey(request.RegistrationToken);
        var session = await _cache.GetAsync<RegisterOtpSession>(key, ct)
            ?? throw AppException.BadRequest("Phiên đăng ký đã hết hạn. Vui lòng thao tác lại.");

        EnsureCooldownElapsed(session.CooldownUntil);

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
        await _otpSender.SendEmailOtpAsync(session.Email, "TECHORA - Mã OTP đăng ký mới", otp, ct);

        return new OtpCooldownResponse(_authOptions.OtpCooldownSeconds, _authOptions.OtpTtlSeconds);
    }

    public async Task<ForgotPasswordResponse> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default)
    {
        var identity = request.Identity.Trim();
        var lower = identity.ToLowerInvariant();

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == lower || u.Phone == identity, ct);
        var useSms = UserMapping.IsPhone(identity);

        // Trả về response trung tính khi không tìm thấy tài khoản để tránh lộ email/SĐT đã đăng ký.
        if (user is null)
        {
            return new ForgotPasswordResponse(
                string.Empty,
                useSms ? "PHONE" : "EMAIL",
                "***",
                _authOptions.OtpTtlSeconds,
                _authOptions.OtpCooldownSeconds);
        }

        useSms = useSms && !string.IsNullOrWhiteSpace(user.Phone);
        var channel = useSms ? "PHONE" : "EMAIL";
        var target = useSms ? user.Phone! : user.Email;
        var otp = UserMapping.GenerateSixDigitOtp();
        var resetToken = Guid.NewGuid().ToString("N");
        var now = DateTimeOffset.UtcNow;

        var session = new ForgotOtpSession(
            user.UserId,
            channel,
            target,
            otp,
            0,
            now.AddSeconds(_authOptions.OtpCooldownSeconds),
            now.AddSeconds(_authOptions.OtpTtlSeconds));

        await _cache.SetAsync(ForgotOtpKey(resetToken), session, TimeSpan.FromSeconds(_authOptions.OtpTtlSeconds), ct);
        await DispatchOtpAsync(channel, target, "TECHORA - Khôi phục mật khẩu", otp, ct);

        return new ForgotPasswordResponse(
            resetToken,
            channel,
            useSms ? UserMapping.MaskPhone(target) : UserMapping.MaskEmail(target),
            _authOptions.OtpTtlSeconds,
            _authOptions.OtpCooldownSeconds);
    }

    public async Task ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default)
    {
        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            throw AppException.BadRequest("Mật khẩu xác nhận không khớp.");
        }

        UserMapping.ValidatePasswordPolicy(request.NewPassword);

        var key = ForgotOtpKey(request.ResetToken);
        var lockToken = Guid.NewGuid().ToString("N");
        var lockKey = $"techora:lock:{key}";
        if (!await _cache.TryAcquireLockAsync(lockKey, lockToken, TimeSpan.FromSeconds(5), ct))
        {
            throw AppException.TooManyRequests("Yêu cầu đặt lại mật khẩu đang được xử lý. Vui lòng thử lại.");
        }

        try
        {
            var session = await _cache.GetAsync<ForgotOtpSession>(key, ct)
                ?? throw AppException.BadRequest("Phiên khôi phục mật khẩu đã hết hạn.");

            if (!string.Equals(session.OtpCode, request.OtpCode.Trim(), StringComparison.Ordinal))
            {
                await HandleInvalidOtpAttemptAsync(
                    key,
                    session.Attempts + 1,
                    session.ExpiresAt,
                    next => session with { Attempts = next },
                    "Nhập sai OTP quá số lần cho phép.",
                    ct);
            }

            await _cache.RemoveAsync(key, ct);
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == session.UserId, ct)
                ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            user.BumpTokenVersion(); // Đăng xuất toàn bộ các phiên cũ sau khi đổi mật khẩu.
            _db.AuditLogs.Add(new AuditLogEntity
            {
                UserId = user.UserId,
                Action = "RESET_PASSWORD",
                EntityName = "USER",
                EntityId = user.UserId.ToString(),
                NewValue = "Password reset via OTP"
            });

            await _db.SaveChangesAsync(ct);
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, ct);
        }
    }

    public async Task<OtpCooldownResponse> ResendForgotOtpAsync(ForgotResendOtpRequest request, CancellationToken ct = default)
    {
        var key = ForgotOtpKey(request.ResetToken);
        var session = await _cache.GetAsync<ForgotOtpSession>(key, ct)
            ?? throw AppException.BadRequest("Phiên khôi phục mật khẩu đã hết hạn.");

        EnsureCooldownElapsed(session.CooldownUntil);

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
        await DispatchOtpAsync(session.Channel, session.Target, "TECHORA - Mã OTP khôi phục mật khẩu mới", otp, ct);

        return new OtpCooldownResponse(_authOptions.OtpCooldownSeconds, _authOptions.OtpTtlSeconds);
    }

    public async Task<RefreshTokenResponse> RefreshTokenAsync(string refreshToken, CancellationToken ct = default)
    {
        var principal = _jwt.ValidateToken(refreshToken, requireRefreshToken: true)
            ?? throw AppException.Unauthorized("Refresh token không hợp lệ hoặc đã hết hạn.");

        var userIdRaw = principal.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        var jti = principal.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        var versionRaw = principal.FindFirst(SecurityConstants.ClaimTokenVersion)?.Value;

        if (!long.TryParse(userIdRaw, out var userId) || string.IsNullOrWhiteSpace(jti) || !long.TryParse(versionRaw, out var tokenVersion))
        {
            throw AppException.Unauthorized("Refresh token không hợp lệ.");
        }

        // Khóa theo từng refresh jti để các request song song từ nhiều tab không gây kích hoạt nhầm thu hồi toàn bộ phiên.
        var lockKey = $"techora:lock:refresh:{userId}:{jti}";
        var lockToken = Guid.NewGuid().ToString("N");
        if (!await _cache.TryAcquireLockAsync(lockKey, lockToken, TimeSpan.FromSeconds(5), ct))
        {
            throw AppException.TooManyRequests("Phiên đang được làm mới, vui lòng thử lại sau giây lát.");
        }

        try
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct)
                ?? throw AppException.Unauthorized("Tài khoản không tồn tại.");

            if (user.Status == UserStatus.LOCKED || user.TokenVersion != tokenVersion)
            {
                throw AppException.Unauthorized("Phiên đăng nhập đã bị thu hồi.");
            }

            var isActive = await _jwt.IsRefreshTokenActiveAsync(userId, jti, ct);
            if (!isActive)
            {
                // Phát hiện refresh token cũ bị dùng lại -> thu hồi toàn bộ phiên đăng nhập của user này.
                user.BumpTokenVersion();
                await _db.SaveChangesAsync(ct);
                throw AppException.Unauthorized("Refresh token đã được sử dụng hoặc bị thu hồi.");
            }

            await _jwt.RevokeRefreshTokenAsync(userId, jti, ct);
            var nextPair = await _jwt.IssueTokenPairAsync(user, ct);

            return new RefreshTokenResponse
            {
                TokenType = "Bearer",
                AccessToken = nextPair.AccessToken,
                RefreshToken = nextPair.RefreshToken,
                ExpiresIn = nextPair.AccessExpiresIn
            };
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, ct);
        }
    }

    public async Task LogoutAsync(string? accessJti, DateTimeOffset? accessExp, string? refreshToken, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(accessJti) && accessExp.HasValue)
        {
            await _jwt.BlacklistAccessTokenAsync(accessJti, accessExp.Value, ct);
        }

        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var principal = _jwt.ValidateToken(refreshToken, requireRefreshToken: true);
            var userIdRaw = principal?.FindFirst(SecurityConstants.ClaimUserId)?.Value;
            var refreshJti = principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
            if (long.TryParse(userIdRaw, out var userId) && !string.IsNullOrWhiteSpace(refreshJti))
            {
                await _jwt.RevokeRefreshTokenAsync(userId, refreshJti, ct);
            }
        }
    }

    public async Task<UserMeResponse> GetCurrentUserAsync(long userId, CancellationToken ct = default)
    {
        var user = await _db.Users
            .AsNoTracking()
            .Include(u => u.Addresses)
            .FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy thông tin người dùng.");

        var defaultAddr = user.Addresses
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.AddressId)
            .FirstOrDefault();

        return new UserMeResponse(
            user.UserId,
            user.Role.ToString(),
            user.FullName,
            user.Email,
            user.Phone ?? string.Empty,
            user.Status.ToString(),
            defaultAddr is not null ? UserMapping.ToAddressDto(defaultAddr) : null);
    }

    public async Task ChangePasswordAsync(long userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            throw AppException.BadRequest("Mật khẩu mới xác nhận không khớp.");
        }

        UserMapping.ValidatePasswordPolicy(request.NewPassword);

        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy tài khoản.");

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
        {
            throw AppException.BadRequest("Mật khẩu hiện tại không chính xác.", "INVALID_CURRENT_PASSWORD");
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.BumpTokenVersion();
        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = user.UserId,
            Action = "CHANGE_PASSWORD",
            EntityName = "USER",
            EntityId = user.UserId.ToString(),
            NewValue = "User changed password"
        });

        await _db.SaveChangesAsync(ct);
    }

    public async Task<TokenSessionResponse> LoginWithGoogleAsync(GoogleLoginRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_authOptions.GoogleClientId))
        {
            throw AppException.BadRequest("Đăng nhập Google chưa được cấu hình trên máy chủ.", "GOOGLE_AUTH_NOT_CONFIGURED");
        }

        GoogleJsonWebSignature.Payload payload;
        try
        {
            payload = await GoogleJsonWebSignature.ValidateAsync(
                request.IdToken.Trim(),
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = [_authOptions.GoogleClientId]
                });
        }
        catch (InvalidJwtException)
        {
            throw AppException.Unauthorized("Mã xác thực Google không hợp lệ hoặc đã hết hạn.", "INVALID_GOOGLE_TOKEN");
        }

        if (!payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
        {
            throw AppException.BadRequest("Tài khoản Google chưa xác thực địa chỉ email.", "GOOGLE_EMAIL_UNVERIFIED");
        }

        var normalizedEmail = payload.Email.Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, ct);

        if (user is null)
        {
            var fallbackName = normalizedEmail.Split('@')[0];
            var fullName = string.IsNullOrWhiteSpace(payload.Name) ? fallbackName : payload.Name.Trim();
            if (fullName.Length > 150)
            {
                fullName = fullName[..150];
            }

            user = new UserEntity
            {
                Role = UserRole.CUSTOMER,
                FullName = fullName,
                Email = normalizedEmail,
                Phone = null,
                // Assign an unguessable random hash so password login stays disabled until the user resets password.
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N")),
                Status = UserStatus.ACTIVE,
                TokenVersion = 0
            };

            _db.Users.Add(user);
            await _db.SaveChangesAsync(ct);
        }
        else if (user.Status == UserStatus.LOCKED)
        {
            throw AppException.Forbidden(
                "Tài khoản của bạn đã bị khóa.",
                "ACCOUNT_LOCKED",
                user.LockReason ?? "Vi phạm chính sách hệ thống TECHORA.");
        }

        var tokens = await _jwt.IssueTokenPairAsync(user, ct);
        return new TokenSessionResponse
        {
            User = UserMapping.ToAuthDto(user),
            TokenType = "Bearer",
            AccessToken = tokens.AccessToken,
            RefreshToken = tokens.RefreshToken,
            ExpiresIn = tokens.AccessExpiresIn
        };
    }

    private Task DispatchOtpAsync(string channel, string target, string emailSubject, string otp, CancellationToken ct) =>
        channel == "PHONE"
            ? _otpSender.SendSmsOtpAsync(target, otp, ct)
            : _otpSender.SendEmailOtpAsync(target, emailSubject, otp, ct);

    private static void EnsureCooldownElapsed(DateTimeOffset cooldownUntil)
    {
        var remaining = (int)Math.Ceiling((cooldownUntil - DateTimeOffset.UtcNow).TotalSeconds);
        if (remaining > 0)
        {
            throw AppException.TooManyRequests($"Vui lòng chờ {remaining} giây trước khi gửi lại mã OTP.");
        }
    }

    // Giữ nguyên thời gian hết hạn gốc của phiên OTP khi tăng số lần nhập sai, tránh kéo dài TTL vô hạn.
    private async Task HandleInvalidOtpAttemptAsync<TSession>(
        string key,
        int nextAttempts,
        DateTimeOffset expiresAt,
        Func<int, TSession> updateAttempts,
        string maxAttemptsMessage,
        CancellationToken ct)
    {
        var remainingTtl = expiresAt - DateTimeOffset.UtcNow;
        if (nextAttempts >= _authOptions.OtpMaxAttempts || remainingTtl <= TimeSpan.Zero)
        {
            await _cache.RemoveAsync(key, ct);
            throw AppException.TooManyRequests(maxAttemptsMessage);
        }

        await _cache.SetAsync(key, updateAttempts(nextAttempts), remainingTtl, ct);
        throw AppException.BadRequest("Mã xác thực OTP không chính xác.", "INVALID_OTP");
    }

    private static string LoginOtpKey(string token) => $"techora:otp:login:{token}";
    private static string RegisterOtpKey(string token) => $"techora:otp:register:{token}";
    private static string ForgotOtpKey(string token) => $"techora:otp:forgot:{token}";
}
