using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Techora.Shared.Caching;
using Techora.Identity.Entities;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Identity.Services;

public sealed record IssuedTokenPair(string AccessToken, string RefreshToken, string RefreshJti, long AccessExpiresIn);

public interface IJwtTokenService
{
    Task<IssuedTokenPair> IssueTokenPairAsync(UserEntity user, CancellationToken ct = default);
    ClaimsPrincipal? ValidateToken(string token, bool requireRefreshToken = false);
    Task<bool> IsRefreshTokenActiveAsync(long userId, string jti, CancellationToken ct = default);
    Task RevokeRefreshTokenAsync(long userId, string jti, CancellationToken ct = default);
    Task BlacklistAccessTokenAsync(string jti, DateTimeOffset expiresAt, CancellationToken ct = default);
    Task<bool> IsAccessTokenBlacklistedAsync(string jti, CancellationToken ct = default);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly ICacheStore _cache;
    private readonly SymmetricSecurityKey _signingKey;

    public JwtTokenService(IOptions<JwtOptions> options, ICacheStore cache)
    {
        _options = options.Value;
        _cache = cache;

        if (string.IsNullOrWhiteSpace(_options.SecretKey) || _options.SecretKey.Length < 32)
        {
            throw new InvalidOperationException("Jwt:SecretKey must be configured and at least 32 characters.");
        }

        _signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.SecretKey));
    }

    public async Task<IssuedTokenPair> IssueTokenPairAsync(UserEntity user, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var accessJti = Guid.NewGuid().ToString("N");
        var refreshJti = Guid.NewGuid().ToString("N");

        var accessToken = BuildJwt(user, SecurityConstants.TokenTypeAccess, accessJti, now, TimeSpan.FromSeconds(_options.AccessExpirationSeconds));
        var refreshToken = BuildJwt(user, SecurityConstants.TokenTypeRefresh, refreshJti, now, TimeSpan.FromSeconds(_options.RefreshExpirationSeconds));

        // Lưu JTI của refresh token đang dùng vào Redis/cache để phục vụ xoay vòng và phát hiện dùng lại token cũ.
        await _cache.SetAsync(
            RefreshKey(user.UserId, refreshJti),
            true,
            TimeSpan.FromSeconds(_options.RefreshExpirationSeconds),
            ct);

        return new IssuedTokenPair(accessToken, refreshToken, refreshJti, _options.AccessExpirationSeconds);
    }

    public ClaimsPrincipal? ValidateToken(string token, bool requireRefreshToken = false)
    {
        var handler = new JwtSecurityTokenHandler();
        try
        {
            var principal = handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = _signingKey,
                ValidateIssuer = true,
                ValidIssuer = _options.Issuer,
                ValidateAudience = true,
                ValidAudience = _options.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero
            }, out var validatedToken);

            if (validatedToken is not JwtSecurityToken jwt ||
                !jwt.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var expectedType = requireRefreshToken
                ? SecurityConstants.TokenTypeRefresh
                : SecurityConstants.TokenTypeAccess;

            var actualType = principal.FindFirst(SecurityConstants.ClaimTokenType)?.Value;
            return string.Equals(actualType, expectedType, StringComparison.Ordinal) ? principal : null;
        }
        catch
        {
            return null;
        }
    }

    public Task<bool> IsRefreshTokenActiveAsync(long userId, string jti, CancellationToken ct = default) =>
        _cache.ExistsAsync(RefreshKey(userId, jti), ct);

    public Task RevokeRefreshTokenAsync(long userId, string jti, CancellationToken ct = default) =>
        _cache.RemoveAsync(RefreshKey(userId, jti), ct);

    public async Task BlacklistAccessTokenAsync(string jti, DateTimeOffset expiresAt, CancellationToken ct = default)
    {
        var remaining = expiresAt - DateTimeOffset.UtcNow;
        if (remaining > TimeSpan.Zero)
        {
            await _cache.SetAsync(BlacklistKey(jti), true, remaining, ct);
        }
    }

    public Task<bool> IsAccessTokenBlacklistedAsync(string jti, CancellationToken ct = default) =>
        _cache.ExistsAsync(BlacklistKey(jti), ct);

    private string BuildJwt(UserEntity user, string tokenType, string jti, DateTime now, TimeSpan lifetime)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Email),
            new(JwtRegisteredClaimNames.Jti, jti),
            new(SecurityConstants.ClaimUserId, user.UserId.ToString()),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(SecurityConstants.ClaimTokenVersion, user.TokenVersion.ToString()),
            new(SecurityConstants.ClaimTokenType, tokenType)
        };

        var creds = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);
        var jwt = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: claims,
            notBefore: now,
            expires: now.Add(lifetime),
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static string RefreshKey(long userId, string jti) => $"techora:auth:refresh:{userId}:{jti}";
    private static string BlacklistKey(string jti) => $"techora:auth:blacklist:{jti}";
}
