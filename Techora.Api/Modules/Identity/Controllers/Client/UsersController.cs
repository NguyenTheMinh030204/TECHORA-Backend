using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Identity.DTOs;
using Techora.Identity.Services;
using Techora.Shared.Contracts;

namespace Techora.Api.Modules.Identity.Controllers.Client;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/users")]
[Route("api/v1/users")]
public sealed class UsersController : ControllerBase
{
    private readonly IUsersService _usersService;

    public UsersController(IUsersService usersService)
    {
        _usersService = usersService;
    }

    [HttpGet("profile")]
    public async Task<ActionResult<ApiResponse<UserProfileResponse>>> GetUserProfile(CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.GetProfileAsync(userId, ct);
        return Ok(ApiResponse<UserProfileResponse>.Ok("Lấy thông tin tài khoản thành công!", result));
    }

    [HttpPost("profile/update-request")]
    public async Task<ActionResult<ApiResponse<ProfileUpdateOtpResponse>>> RequestProfileUpdate(
        [FromBody] ProfileUpdateRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.RequestProfileUpdateAsync(userId, request, ct);
        return Ok(ApiResponse<ProfileUpdateOtpResponse>.Ok(
            "Thông tin hợp lệ. Mã xác thực OTP đã được gửi đến email của bạn để xác nhận cập nhật!", result));
    }

    [HttpPost("profile/update-confirm")]
    public async Task<ActionResult<ApiResponse<UserProfileResponse>>> ConfirmProfileUpdate(
        [FromBody] ProfileUpdateConfirmRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.ConfirmProfileUpdateAsync(userId, request, ct);
        return Ok(ApiResponse<UserProfileResponse>.Ok(
            "Xác thực OTP thành công. Thông tin cá nhân đã được cập nhật!", result));
    }

    [HttpPost("profile/resend-otp")]
    public async Task<ActionResult<ApiResponse<ProfileUpdateOtpResponse>>> ResendProfileUpdateOtp(
        [FromBody] ProfileResendOtpRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.ResendProfileUpdateOtpAsync(userId, request, ct);
        return Ok(ApiResponse<ProfileUpdateOtpResponse>.Ok(
            "Mã xác thực OTP mới đã được gửi lại vào email của bạn!", result));
    }

    [HttpPut("profile/avatar")]
    public async Task<ActionResult<ApiResponse<UserProfileResponse>>> UpdateAvatar(
        [FromBody] UpdateAvatarRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.UpdateAvatarAsync(userId, request, ct);
        return Ok(ApiResponse<UserProfileResponse>.Ok(
            request.Remove ? "Đã xóa ảnh đại diện!" : "Cập nhật ảnh đại diện thành công!", result));
    }

    [HttpGet("addresses")]
    public async Task<ActionResult<ApiResponse<List<UserAddressDto>>>> GetUserAddresses(CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.GetAddressesAsync(userId, ct);
        return Ok(ApiResponse<List<UserAddressDto>>.Ok("Lấy sổ địa chỉ thành công!", result));
    }

    [HttpPost("addresses")]
    public async Task<ActionResult<ApiResponse<UserAddressDto>>> CreateUserAddress(
        [FromBody] UserAddressRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.CreateAddressAsync(userId, request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<UserAddressDto>.Created("Thêm địa chỉ giao hàng mới thành công!", result));
    }

    [HttpPut("addresses/{addressId:long}")]
    public async Task<ActionResult<ApiResponse<UserAddressDto>>> UpdateUserAddress(
        long addressId, [FromBody] UserAddressRequest request, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.UpdateAddressAsync(userId, addressId, request, ct);
        return Ok(ApiResponse<UserAddressDto>.Ok("Cập nhật địa chỉ nhận hàng thành công!", result));
    }

    [HttpPatch("addresses/{addressId:long}/default")]
    public async Task<ActionResult<ApiResponse<SetDefaultAddressResponse>>> SetDefaultAddress(
        long addressId, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.SetDefaultAddressAsync(userId, addressId, ct);
        return Ok(ApiResponse<SetDefaultAddressResponse>.Ok(
            $"Đã đặt địa chỉ ID {addressId} làm mặc định thành công!", result));
    }

    [HttpDelete("addresses/{addressId:long}")]
    public async Task<ActionResult<ApiResponse<DeleteAddressResponse>>> DeleteUserAddress(
        long addressId, CancellationToken ct)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.DeleteAddressAsync(userId, addressId, ct);
        return Ok(ApiResponse<DeleteAddressResponse>.Ok("Đã xóa địa chỉ nhận hàng thành công!", result));
    }

    [HttpGet("search-history")]
    public async Task<ActionResult<ApiResponse<List<UserSearchHistoryItemDto>>>> GetSearchHistory(
        [FromQuery] int limit = 8, CancellationToken ct = default)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.GetSearchHistoryAsync(userId, limit, ct);
        return Ok(ApiResponse<List<UserSearchHistoryItemDto>>.Ok("Lấy lịch sử tìm kiếm thành công!", result));
    }

    [HttpPost("search-history")]
    public async Task<ActionResult<ApiResponse<List<UserSearchHistoryItemDto>>>> SaveSearchHistory(
        [FromBody] SaveSearchHistoryRequest request, CancellationToken ct = default)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        var result = await _usersService.SaveSearchHistoryAsync(userId, request.Keyword, ct);
        return Ok(ApiResponse<List<UserSearchHistoryItemDto>>.Ok("Đã lưu lịch sử tìm kiếm!", result));
    }

    [HttpDelete("search-history/{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteSearchHistoryItem(long id, CancellationToken ct = default)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        await _usersService.DeleteSearchHistoryItemAsync(userId, id, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa mục lịch sử tìm kiếm!", null));
    }

    [HttpDelete("search-history")]
    public async Task<ActionResult<ApiResponse<object>>> ClearSearchHistory(CancellationToken ct = default)
    {
        var userId = AuthenticationController.GetRequiredUserId(User);
        await _usersService.ClearSearchHistoryAsync(userId, ct);
        return Ok(ApiResponse<object>.Ok("Đã xóa toàn bộ lịch sử tìm kiếm!", null));
    }
}
