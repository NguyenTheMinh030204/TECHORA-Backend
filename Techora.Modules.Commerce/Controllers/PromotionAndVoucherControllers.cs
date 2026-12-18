using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Commerce.Dtos;
using Techora.Modules.Commerce.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Modules.Commerce.Controllers;

[ApiController]
[Route("nextgen/api/v1/promotions")]
[Route("api/v1/promotions")]
public sealed class PromotionsController : ControllerBase
{
    private readonly IPromotionService _service;

    public PromotionsController(IPromotionService service) => _service = service;

    [HttpGet("active")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ActivePromotionResponseDto>>>> GetActivePromotions(CancellationToken ct)
    {
        var data = await _service.GetActivePromotionsAsync(ct);
        var message = data.Count == 0
            ? "Hiện tại không có chiến dịch Flash Sale nào đang hoạt động"
            : "Lấy danh sách khuyến mãi đang diễn ra thành công";
        return Ok(ApiResponse<List<ActivePromotionResponseDto>>.Ok(message, data));
    }
}

[ApiController]
[Authorize(Roles = SecurityConstants.RoleAdmin)]
[Route("nextgen/api/v1/admin/promotions")]
[Route("api/v1/admin/promotions")]
public sealed class AdminPromotionsController : ControllerBase
{
    private readonly IPromotionService _service;

    public AdminPromotionsController(IPromotionService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<AdminPromotionItemResponseDto>>>> GetAdminPromotions(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? status = "ALL",
        CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<AdminPromotionItemResponseDto>>.Ok(
            "Lấy danh sách chiến dịch khuyến mãi thành công",
            await _service.GetAdminPromotionsAsync(page, size, status, ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CreatePromotionResponseDto>>> CreatePromotion(
        [FromBody] CreatePromotionRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreatePromotionResponseDto>.Created(
                "Tạo mới chiến dịch khuyến mãi thành công!",
                await _service.CreatePromotionAsync(GetUserId(), request, ct)));

    [HttpPut("{id:long}/status")]
    public async Task<ActionResult<ApiResponse<UpdatePromotionStatusResponseDto>>> UpdatePromotionStatus(
        long id, [FromBody] UpdatePromotionStatusRequest request, CancellationToken ct) =>
        Ok(ApiResponse<UpdatePromotionStatusResponseDto>.Ok(
            "Cập nhật trạng thái chiến dịch khuyến mãi thành công!",
            await _service.UpdatePromotionStatusAsync(GetUserId(), id, request, ct)));

    [HttpDelete("{id:long}")]
    public async Task<ActionResult<ApiResponse<object>>> DeletePromotion(long id, CancellationToken ct)
    {
        await _service.DeletePromotionAsync(GetUserId(), id, ct);
        return Ok(ApiResponse<object>.Ok("Xóa chiến dịch khuyến mãi thành công!", null));
    }

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

[ApiController]
[Route("nextgen/api/v1/vouchers")]
[Route("api/v1/vouchers")]
public sealed class VouchersController : ControllerBase
{
    private readonly IVoucherService _service;

    public VouchersController(IVoucherService service) => _service = service;

    [HttpGet("valid")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<ValidVoucherResponseDto>>>> GetValidVouchers(
        [FromQuery] decimal? minOrderValue = null, CancellationToken ct = default) =>
        Ok(ApiResponse<List<ValidVoucherResponseDto>>.Ok(
            "Lấy danh sách mã giảm giá khả dụng thành công",
            await _service.GetValidVouchersAsync(minOrderValue, ct)));

    [HttpPost("apply")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<ApplyVoucherResponseDto>>> ApplyVoucher(
        [FromBody] ApplyVoucherRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ApplyVoucherResponseDto>.Ok(
            "Áp dụng mã giảm giá thành công!",
            await _service.ApplyVoucherAsync(request, ct)));
}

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
