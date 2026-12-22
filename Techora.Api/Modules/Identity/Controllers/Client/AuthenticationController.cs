using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using Techora.Identity.DTOs;
using Techora.Identity.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Identity.Controllers.Client;

[ApiController]
[Route("nextgen/api/v1/auth")]
[Route("api/v1/auth")]
public sealed class AuthenticationController : ControllerBase
{
    private readonly IAuthenticationService _authService;
    private readonly JwtOptions _jwtOptions;
    private readonly AuthOptions _authOptions;

    public AuthenticationController(
        IAuthenticationService authService,
        IOptions<JwtOptions> jwtOptions,
        IOptions<AuthOptions> authOptions)
    {
        _authService = authService;
        _jwtOptions = jwtOptions.Value;
        _authOptions = authOptions.Value;
    }

    [HttpPost("login")]
    [HttpPost("login-initiate")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<LoginInitiateResponse>>> LoginInitiate(
        [FromBody] LoginInitiateRequest request, CancellationToken ct)
    {
        var result = await _authService.InitiateLoginAsync(request, ct);
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            AttachRefreshCookie(result.RefreshToken);
            result.RefreshToken = null;
        }

        var message = result.OtpRequired
            ? "Thông tin hợp lệ. Mã xác thực OTP đã được gửi."
            : "Đăng nhập thành công!";

        return Ok(ApiResponse<LoginInitiateResponse>.Ok(message, result));
    }

    [HttpPost("google")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<TokenSessionResponse>>> GoogleLogin(
        [FromBody] GoogleLoginRequest request, CancellationToken ct)
    {
        var result = await _authService.LoginWithGoogleAsync(request, ct);
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            AttachRefreshCookie(result.RefreshToken);
            result.RefreshToken = null;
        }

        return Ok(ApiResponse<TokenSessionResponse>.Ok("Đăng nhập bằng Google thành công!", result));
    }

    [HttpPost("login-verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<TokenSessionResponse>>> LoginVerifyOtp(
        [FromBody] LoginVerifyOtpRequest request, CancellationToken ct)
    {
        var result = await _authService.VerifyLoginOtpAsync(request, ct);
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            AttachRefreshCookie(result.RefreshToken);
            result.RefreshToken = null;
        }

        return Ok(ApiResponse<TokenSessionResponse>.Ok("Đăng nhập thành công!", result));
    }

    [HttpPost("login-resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<OtpCooldownResponse>>> LoginResendOtp(
        [FromBody] LoginResendOtpRequest request, CancellationToken ct)
    {
        var result = await _authService.ResendLoginOtpAsync(request, ct);
        return Ok(ApiResponse<OtpCooldownResponse>.Ok("Mã OTP mới đã được gửi lại thành công.", result));
    }

    [HttpPost("register-initiate")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<RegisterInitiateResponse>>> RegisterInitiate(
        [FromBody] RegisterInitiateRequest request, CancellationToken ct)
    {
        var result = await _authService.InitiateRegisterAsync(request, ct);
        return Ok(ApiResponse<RegisterInitiateResponse>.Ok("Mã xác thực kích hoạt tài khoản đã được gửi về Email của bạn.", result));
    }

    [HttpPost("register-verify-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<TokenSessionResponse>>> RegisterVerifyOtp(
        [FromBody] RegisterVerifyOtpRequest request, CancellationToken ct)
    {
        var result = await _authService.VerifyRegisterOtpAsync(request, ct);
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            AttachRefreshCookie(result.RefreshToken);
            result.RefreshToken = null;
        }

        return StatusCode(StatusCodes.Status201Created, ApiResponse<TokenSessionResponse>.Created("Đăng ký và kích hoạt tài khoản thành công!", result));
    }

    [HttpPost("register-resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<OtpCooldownResponse>>> RegisterResendOtp(
        [FromBody] RegisterResendOtpRequest request, CancellationToken ct)
    {
        var result = await _authService.ResendRegisterOtpAsync(request, ct);
        return Ok(ApiResponse<OtpCooldownResponse>.Ok("Mã xác thực mới đã được gửi lại vào hòm thư Email.", result));
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<ForgotPasswordResponse>>> ForgotPassword(
        [FromBody] ForgotPasswordRequest request, CancellationToken ct)
    {
        var result = await _authService.ForgotPasswordAsync(request, ct);
        return Ok(ApiResponse<ForgotPasswordResponse>.Ok("Nếu tài khoản tồn tại, mã OTP khôi phục mật khẩu đã được gửi.", result));
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword(
        [FromBody] ResetPasswordRequest request, CancellationToken ct)
    {
        await _authService.ResetPasswordAsync(request, ct);
        return Ok(ApiResponse<object>.Ok("Đặt lại mật khẩu thành công! Vui lòng đăng nhập lại với mật khẩu mới.", null));
    }

    [HttpPost("forgot-resend-otp")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<OtpCooldownResponse>>> ForgotResendOtp(
        [FromBody] ForgotResendOtpRequest request, CancellationToken ct)
    {
        var result = await _authService.ResendForgotOtpAsync(request, ct);
        return Ok(ApiResponse<OtpCooldownResponse>.Ok("Mã OTP khôi phục mật khẩu mới đã được gửi lại.", result));
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<ApiResponse<RefreshTokenResponse>>> RefreshToken(
        [FromBody] RefreshTokenRequest? request, CancellationToken ct)
    {
        var cookieToken = Request.Cookies[SecurityConstants.RefreshCookieName];
        var effectiveToken = !string.IsNullOrWhiteSpace(request?.RefreshToken) ? request!.RefreshToken! : cookieToken;

        if (string.IsNullOrWhiteSpace(effectiveToken))
        {
            throw AppException.Unauthorized("Refresh token không được để trống.");
        }

        var result = await _authService.RefreshTokenAsync(effectiveToken, ct);
        if (!string.IsNullOrWhiteSpace(result.RefreshToken))
        {
            AttachRefreshCookie(result.RefreshToken);
            result.RefreshToken = null;
        }

        return Ok(ApiResponse<RefreshTokenResponse>.Ok(result));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<object>>> Logout(
        [FromBody] RefreshTokenRequest? body, CancellationToken ct)
    {
        var cookieToken = Request.Cookies[SecurityConstants.RefreshCookieName];
        var effectiveRefreshToken = !string.IsNullOrWhiteSpace(body?.RefreshToken) ? body!.RefreshToken : cookieToken;

        var accessJti = User.FindFirst(JwtRegisteredClaimNames.Jti)?.Value;
        DateTimeOffset? accessExp = null;
        var expRaw = User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value;
        if (long.TryParse(expRaw, out var expUnix))
        {
            accessExp = DateTimeOffset.FromUnixTimeSeconds(expUnix);
        }

        await _authService.LogoutAsync(accessJti, accessExp, effectiveRefreshToken, ct);
        ClearRefreshCookie();

        return Ok(ApiResponse<object>.Ok("Đăng xuất tài khoản thành công", null));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserMeResponse>>> GetCurrentUser(CancellationToken ct)
    {
        var userId = GetRequiredUserId(User);
        var result = await _authService.GetCurrentUserAsync(userId, ct);
        return Ok(ApiResponse<UserMeResponse>.Ok(result));
    }

    [HttpPut("change-password")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> ChangePassword(
        [FromBody] ChangePasswordRequest request, CancellationToken ct)
    {
        var userId = GetRequiredUserId(User);
        await _authService.ChangePasswordAsync(userId, request, ct);
        return Ok(ApiResponse<object>.Ok("Đổi mật khẩu thành công. Vui lòng ghi nhớ mật khẩu mới của bạn.", null));
    }

    private void AttachRefreshCookie(string refreshToken)
    {
        Response.Cookies.Append(SecurityConstants.RefreshCookieName, refreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = _authOptions.CookieSecure,
            SameSite = SameSiteMode.Lax,
            Path = SecurityConstants.RefreshCookiePath,
            MaxAge = TimeSpan.FromSeconds(Math.Max(1, _jwtOptions.RefreshExpirationSeconds))
        });
    }

    private void ClearRefreshCookie()
    {
        Response.Cookies.Delete(SecurityConstants.RefreshCookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = _authOptions.CookieSecure,
            SameSite = SameSiteMode.Lax,
            Path = SecurityConstants.RefreshCookiePath
        });
    }

    internal static long GetRequiredUserId(ClaimsPrincipal user)
    {
        var raw = user.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        if (!long.TryParse(raw, out var userId))
        {
            throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
        }
        return userId;
    }
}
