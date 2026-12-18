using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Commerce.Controllers.Admin;

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/vouchers")]
[Route("api/v1/admin/vouchers")]
public sealed class AdminVouchersController : ControllerBase
{
    private readonly IVoucherService _service;

    public AdminVouchersController(IVoucherService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<AdminVoucherItemResponseDto>>>> GetAdminVouchers(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? keyword = null,
        [FromQuery] string? status = "ALL",
        CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<AdminVoucherItemResponseDto>>.Ok(
            "Lấy danh sách mã giảm giá quản trị thành công",
            await _service.GetAdminVouchersAsync(page, size, keyword, status, ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CreateVoucherResponseDto>>> CreateVoucher(
        [FromBody] CreateVoucherRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreateVoucherResponseDto>.Created(
                "Khởi tạo mã Voucher thành công!",
                await _service.CreateVoucherAsync(GetUserId(), request, ct)));

    [HttpPatch("{id:long}/toggle")]
    public async Task<ActionResult<ApiResponse<ToggleVoucherResponseDto>>> ToggleVoucher(
        long id, CancellationToken ct) =>
        Ok(ApiResponse<ToggleVoucherResponseDto>.Ok(
            "Thay đổi trạng thái kích hoạt Voucher thành công!",
            await _service.ToggleVoucherAsync(GetUserId(), id, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
