using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Techora.Identity.Entities;
using Techora.Identity.DTOs;
using Techora.Shared.Exceptions;

namespace Techora.Identity.Services;

internal static partial class UserMapping
{
    private static readonly Regex StrongPasswordRegex = StrongPasswordPattern();
    private static readonly Regex VietnamPhoneRegex = VietnamPhonePattern();

    public static AuthUserDto ToAuthDto(UserEntity user) => new(
        user.UserId,
        user.FullName,
        user.Email,
        user.Phone ?? string.Empty,
        user.Role.ToString(),
        user.Status.ToString(),
        user.AvatarUrl);

    public static UserAddressDto ToAddressDto(UserAddressEntity addr) => new(
        addr.AddressId,
        addr.RecipientName,
        addr.Phone,
        addr.ProvinceCode,
        addr.ProvinceName,
        addr.WardCode,
        addr.WardName,
        addr.StreetDetail,
        addr.ProvinceName ?? string.Empty,
        string.Empty,
        addr.WardName ?? string.Empty,
        addr.AddressLine,
        addr.IsDefault);

    public static UserProfileResponse ToProfileResponse(UserEntity user, IEnumerable<UserAddressEntity> addresses)
    {
        var list = addresses
            .OrderByDescending(a => a.IsDefault)
            .ThenByDescending(a => a.AddressId)
            .Select(ToAddressDto)
            .ToList();

        return new UserProfileResponse(
            user.UserId,
            user.FullName,
            user.Email,
            user.Phone ?? string.Empty,
            user.Role.ToString(),
            user.Status.ToString(),
            user.LockReason,
            user.CreatedAt.ToString("O"),
            user.UpdatedAt.ToString("O"),
            list,
            list.FirstOrDefault(a => a.IsDefault) ?? list.FirstOrDefault(),
            user.AvatarUrl);
    }

    public static string GenerateSixDigitOtp() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");

    public static void ValidatePasswordPolicy(string password)
    {
        if (string.IsNullOrWhiteSpace(password) || !StrongPasswordRegex.IsMatch(password))
        {
            throw AppException.BadRequest(
                "Mật khẩu phải có tối thiểu 8 ký tự, bao gồm chữ hoa, chữ thường, số và ký tự đặc biệt.",
                "WEAK_PASSWORD");
        }
    }

    public static bool IsPhone(string identity) =>
        VietnamPhoneRegex.IsMatch(identity.Trim());

    public static string MaskEmail(string email)
    {
        var at = email.IndexOf('@');
        if (at <= 2) return "***" + (at >= 0 ? email[at..] : string.Empty);
        return string.Concat(email.AsSpan(0, 2), "***", email.AsSpan(at));
    }

    public static string MaskPhone(string phone)
    {
        var trimmed = phone.Trim();
        if (trimmed.Length < 6) return "****";
        return string.Concat(trimmed.AsSpan(0, 3), "****", trimmed.AsSpan(trimmed.Length - 3));
    }

    public static string BuildAddressLine(UserAddressRequest req)
    {
        if (!string.IsNullOrWhiteSpace(req.AddressLine))
        {
            return req.AddressLine.Trim();
        }

        var parts = new[]
        {
            req.StreetDetail?.Trim(),
            (req.WardName ?? req.Ward)?.Trim(),
            req.District?.Trim(),
            (req.ProvinceName ?? req.Province)?.Trim()
        }.Where(s => !string.IsNullOrWhiteSpace(s));

        var joined = string.Join(", ", parts);
        if (string.IsNullOrWhiteSpace(joined))
        {
            throw AppException.BadRequest("Địa chỉ giao hàng không được để trống.");
        }
        return joined;
    }

    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z0-9]).{8,}$")]
    private static partial Regex StrongPasswordPattern();

    [GeneratedRegex(@"^(0|\+84)[0-9]{9,10}$")]
    private static partial Regex VietnamPhonePattern();
}
