using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Techora.Identity.DTOs;

// DTO Đăng nhập / Đăng ký (khớp với types/auth.ts bên Frontend)

public sealed record LoginInitiateRequest(
    [Required(ErrorMessage = "Vui lòng nhập email hoặc số điện thoại")] string Identity,
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu")] string Password);

public sealed record GoogleLoginRequest(
    [Required(ErrorMessage = "Thiếu mã xác thực Google")] string IdToken);

public sealed record AuthUserDto(
    long UserId,
    string FullName,
    string Email,
    string Phone,
    string Role,
    string Status,
    string? AvatarUrl = null);

public sealed class LoginInitiateResponse
{
    public bool OtpRequired { get; set; }
    public string? Channel { get; set; }
    public string? TargetMasked { get; set; }
    public string? SessionToken { get; set; }
    public int? ExpiresInSeconds { get; set; }
    public int? CooldownSeconds { get; set; }
    public AuthUserDto? User { get; set; }
    public string? TokenType { get; set; }
    public string? AccessToken { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefreshToken { get; set; }
    public long? ExpiresIn { get; set; }
}

public sealed record LoginVerifyOtpRequest(
    [Required] string SessionToken,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode);

public sealed class TokenSessionResponse
{
    public AuthUserDto User { get; set; } = null!;
    public string TokenType { get; set; } = "Bearer";
    public string AccessToken { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefreshToken { get; set; }
    public long ExpiresIn { get; set; }
}

public sealed record LoginResendOtpRequest([Required] string SessionToken);

public sealed record OtpCooldownResponse(int CooldownSeconds, int ExpiresInSeconds);

public sealed record RegisterInitiateRequest(
    [Required, MaxLength(150)] string FullName,
    [Required, MaxLength(30)] string Phone,
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MinLength(8), MaxLength(200)] string Password,
    [Required, MaxLength(200)] string ConfirmPassword);

public sealed record RegisterInitiateResponse(
    string Channel,
    string TargetEmail,
    string RegistrationToken,
    int ExpiresInSeconds,
    int CooldownSeconds);

public sealed record RegisterVerifyOtpRequest(
    [Required] string RegistrationToken,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode);

public sealed record RegisterResendOtpRequest([Required] string RegistrationToken);

public sealed record ForgotPasswordRequest([Required] string Identity);

public sealed record ForgotPasswordResponse(
    string ResetToken,
    string Channel,
    string TargetMasked,
    int ExpiresInSeconds,
    int CooldownSeconds);

public sealed record ResetPasswordRequest(
    [Required] string ResetToken,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode,
    [Required, MinLength(8), MaxLength(200)] string NewPassword,
    [Required, MaxLength(200)] string ConfirmNewPassword);

public sealed record ForgotResendOtpRequest([Required] string ResetToken);

public sealed record RefreshTokenRequest(string? RefreshToken);

public sealed class RefreshTokenResponse
{
    public string TokenType { get; set; } = "Bearer";
    public string AccessToken { get; set; } = string.Empty;

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RefreshToken { get; set; }
    public long ExpiresIn { get; set; }
}

public sealed record ChangePasswordRequest(
    [Required, MaxLength(200)] string CurrentPassword,
    [Required, MinLength(8), MaxLength(200)] string NewPassword,
    [Required, MaxLength(200)] string ConfirmNewPassword);

public sealed record UserAddressDto(
    long AddressId,
    string RecipientName,
    string Phone,
    string? ProvinceCode,
    string? ProvinceName,
    string? WardCode,
    string? WardName,
    string? StreetDetail,
    string Province,
    string District,
    string Ward,
    string AddressLine,
    bool IsDefault);

public sealed record UserMeResponse(
    long UserId,
    string Role,
    string FullName,
    string Email,
    string Phone,
    string Status,
    UserAddressDto? DefaultAddress);

// DTO Hồ sơ & Địa chỉ người dùng (khớp với types/user.ts bên Frontend)

public sealed record UserProfileResponse(
    long UserId,
    string FullName,
    string Email,
    string Phone,
    string Role,
    string Status,
    string? LockReason,
    string CreatedAt,
    string UpdatedAt,
    List<UserAddressDto> Addresses,
    UserAddressDto? DefaultAddress,
    string? AvatarUrl = null);

public sealed record UpdateAvatarRequest(
    string? UploadId = null,
    bool Remove = false);

public sealed record ProfileUpdateRequest(
    [Required, MaxLength(150)] string FullName,
    [Required, MaxLength(30)] string Phone,
    [Required, EmailAddress, MaxLength(255)] string Email);

public sealed record ProfileUpdateOtpResponse(
    string OtpSessionToken,
    string TargetEmailMasked,
    int ExpiresInSeconds,
    int ResendCooldownSeconds);

public sealed record ProfileUpdateConfirmRequest(
    [Required] string OtpSessionToken,
    [Required, StringLength(6, MinimumLength = 6)] string OtpCode);

public sealed record ProfileResendOtpRequest([Required] string OtpSessionToken);

public sealed record UserAddressRequest(
    [Required, MaxLength(150)] string RecipientName,
    [Required, MaxLength(30)] string Phone,
    [MaxLength(32)] string? ProvinceCode,
    [MaxLength(120)] string? ProvinceName,
    [MaxLength(32)] string? WardCode,
    [MaxLength(120)] string? WardName,
    [MaxLength(255)] string? StreetDetail,
    [MaxLength(500)] string? AddressLine,
    bool? IsDefault,
    [MaxLength(120)] string? Province,
    [MaxLength(120)] string? District,
    [MaxLength(120)] string? Ward);

public sealed record SetDefaultAddressResponse(long AddressId, bool IsDefault);
public sealed record DeleteAddressResponse(long DeletedAddressId);

// DTO Quản lý người dùng cho Admin (khớp với types/user.ts bên Frontend)

public sealed record AdminUserItemDto(
    long UserId,
    string FullName,
    string Email,
    string Phone,
    string Role,
    string Status,
    string? LockReason,
    int TotalOrders,
    decimal TotalSpent,
    string CreatedAt);

public sealed record UserSummaryDto(
    int TotalUsers,
    int AdminCount,
    int StaffCount,
    int CustomerCount,
    int LockedCount);

public sealed record AdminUsersListResponse(
    int CurrentPage,
    int PageSize,
    int TotalPages,
    long TotalElements,
    List<AdminUserItemDto> Items,
    List<AdminUserItemDto> Content,
    int Page,
    int Size,
    bool HasNext,
    UserSummaryDto Summary,
    int TotalUsers,
    int AdminCount,
    int StaffCount,
    int CustomerCount,
    int LockedCount);

public sealed record AdminUserStatsResponse(
    int TotalUsers,
    int TotalAdmins,
    int TotalStaffs,
    int TotalLocked);

public sealed record AdminAuditLogDto(
    long LogId,
    string Action,
    string EntityName,
    string? OldValue,
    string? NewValue,
    string CreatedAt);

public sealed record AdminUserDetailResponse(
    long UserId,
    string FullName,
    string Email,
    string Phone,
    string Role,
    string Status,
    string? LockReason,
    string CreatedAt,
    string UpdatedAt,
    UserProfileResponse Profile,
    List<UserAddressDto> Addresses,
    List<AdminAuditLogDto> AuditLogs);

public sealed record CreateInternalUserRequest(
    [Required, MaxLength(150)] string FullName,
    [Required, EmailAddress, MaxLength(255)] string Email,
    [Required, MaxLength(30)] string Phone,
    [Required, MinLength(8)] string Password,
    [Required] string Role);

public sealed record UpdateUserStatusRequest(
    [Required] string Status,
    string? LockReason);

public sealed record UpdateUserRoleRequest(
    [Required] string Role,
    string? Reason);

public sealed record UserSearchHistoryItemDto(
    long Id,
    string Keyword,
    string SearchedAt);

public sealed record SaveSearchHistoryRequest(
    [Required, MaxLength(120)] string Keyword);
