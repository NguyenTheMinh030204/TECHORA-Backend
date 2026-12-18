using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Ordering.DTOs;
using Techora.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Ordering.Controllers.Admin;

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/returns")]
[Route("api/v1/admin/returns")]
public sealed class AdminReturnsController : ControllerBase
{
    private readonly IReturnService _service;

    public AdminReturnsController(IReturnService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminReturnListResponseDto>>> GetAdminReturns(
        [FromQuery] int page = 1,
        [FromQuery] int limit = 20,
        [FromQuery] int? size = null,
        [FromQuery] string? status = "ALL",
        [FromQuery] string? orderCode = null,
        [FromQuery] string sortBy = "createdAt",
        [FromQuery] string sortDir = "desc",
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminReturnListResponseDto>.Ok(
            "Lấy danh sách yêu cầu đổi trả thành công!",
            await _service.GetAdminReturnsAsync(page, size ?? limit, status, orderCode, sortBy, sortDir, ct)));

    [HttpPut("{id:long}/inspect")]
    public async Task<ActionResult<ApiResponse<InspectReturnResponseDto>>> InspectReturn(
        long id, [FromBody] InspectReturnRequest request, CancellationToken ct)
    {
        var resp = await _service.InspectReturnAsync(GetUserId(), id, request, ct);
        var msg = resp.Status switch
        {
            "APPROVED" => "Đã hoàn tất giám định, lập biên bản nhập hoàn kho và phê duyệt hoàn tiền thành công!",
            "INSPECTING" => "Đã ghi nhận biên bản thẩm định ngoại quan thành công!",
            _ => "Đã từ chối yêu cầu đổi trả và lập biên bản kiểm định!"
        };
        return Ok(ApiResponse<InspectReturnResponseDto>.Ok(msg, resp));
    }

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
