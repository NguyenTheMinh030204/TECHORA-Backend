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
