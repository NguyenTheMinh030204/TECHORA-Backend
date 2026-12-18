using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Api.Modules.Identity.Controllers.Client;
using Techora.Identity.DTOs;
using Techora.Identity.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Identity.Controllers.Admin;

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/users")]
[Route("api/v1/admin/users")]
public sealed class AdminUsersController : ControllerBase
{
    private readonly IAdminUsersService _adminUsersService;

    public AdminUsersController(IAdminUsersService adminUsersService)
    {
        _adminUsersService = adminUsersService;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminUsersListResponse>>> GetUsersList(
        [FromQuery] int page = 1,
        [FromQuery] int? limit = null,
        [FromQuery] int? size = null,
        [FromQuery] string? search = null,
        [FromQuery] string? keyword = null,
        [FromQuery] string? role = null,
        [FromQuery] string? status = null,
        [FromQuery] string sortBy = "createdAt",
        [FromQuery] string sortDir = "desc",
        CancellationToken ct = default)
    {
        var effectiveLimit = limit ?? size ?? 15;
        var effectiveSearch = search ?? keyword;
        var result = await _adminUsersService.GetUsersListAsync(
            page, effectiveLimit, effectiveSearch, role, status, sortBy, sortDir, ct);

        return Ok(ApiResponse<AdminUsersListResponse>.Ok("Lấy danh sách người dùng thành công!", result));
    }

    [HttpGet("stats")]
    public async Task<ActionResult<ApiResponse<AdminUserStatsResponse>>> GetUserStats(CancellationToken ct)
    {
        var result = await _adminUsersService.GetUserStatsAsync(ct);
        return Ok(ApiResponse<AdminUserStatsResponse>.Ok("Lấy thống kê người dùng thành công!", result));
    }

    [HttpGet("{userId:long}")]
    public async Task<ActionResult<ApiResponse<AdminUserDetailResponse>>> GetUserDetail(long userId, CancellationToken ct)
    {
        var result = await _adminUsersService.GetUserDetailAsync(userId, ct);
        return Ok(ApiResponse<AdminUserDetailResponse>.Ok("Lấy chi tiết tài khoản thành công!", result));
    }

    [HttpPost("internal")]
    public async Task<ActionResult<ApiResponse<AuthUserDto>>> CreateInternalUser(
        [FromBody] CreateInternalUserRequest request, CancellationToken ct)
    {
        var adminId = AuthenticationController.GetRequiredUserId(User);
        var result = await _adminUsersService.CreateInternalUserAsync(adminId, request, ct);
        return StatusCode(StatusCodes.Status201Created,
            ApiResponse<AuthUserDto>.Created("Cấp tài khoản nhân viên nội bộ thành công!", result));
    }

    [HttpPatch("{userId:long}/status")]
    public async Task<ActionResult<ApiResponse<AuthUserDto>>> UpdateUserStatus(
        long userId, [FromBody] UpdateUserStatusRequest request, CancellationToken ct)
    {
        var adminId = AuthenticationController.GetRequiredUserId(User);
        var result = await _adminUsersService.UpdateUserStatusAsync(adminId, userId, request, ct);
        return Ok(ApiResponse<AuthUserDto>.Ok("Cập nhật trạng thái tài khoản thành công!", result));
    }

    [HttpPatch("{userId:long}/role")]
    public async Task<ActionResult<ApiResponse<AuthUserDto>>> UpdateUserRole(
        long userId, [FromBody] UpdateUserRoleRequest request, CancellationToken ct)
    {
        var adminId = AuthenticationController.GetRequiredUserId(User);
        var result = await _adminUsersService.UpdateUserRoleAsync(adminId, userId, request, ct);
        return Ok(ApiResponse<AuthUserDto>.Ok("Thay đổi quyền hạn tài khoản thành công!", result));
    }
}
