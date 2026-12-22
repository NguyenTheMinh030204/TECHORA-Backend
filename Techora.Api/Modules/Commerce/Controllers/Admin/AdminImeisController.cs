using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Commerce.Controllers.Admin;

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleAdmin},{SecurityConstants.RoleStaff}")]
[Route("nextgen/api/v1/admin/imeis")]
[Route("api/v1/admin/imeis")]
public sealed class AdminImeisController : ControllerBase
{
    private readonly IImeiService _service;

    public AdminImeisController(IImeiService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminImeiListResponseDto>>> GetImeis(
        [FromQuery] int page = 1,
        [FromQuery] int size = 20,
        [FromQuery] long? variantId = null,
        [FromQuery] long? productId = null,
        [FromQuery] string? status = "ALL",
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminImeiListResponseDto>.Ok(
            await _service.GetImeisAsync(page, size, variantId, productId, status, search, ct)));

    [HttpGet("variant/{variantId:long}/available")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetAvailableByVariant(
        long variantId, [FromQuery] int limit = 100, CancellationToken ct = default) =>
        Ok(ApiResponse<List<string>>.Ok(
            await _service.GetAvailableImeisByVariantAsync(variantId, limit, ct)));

    [HttpPost("generate-preview")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GeneratePreview(
        [FromBody] GenerateImeiPreviewRequest request, CancellationToken ct) =>
        Ok(ApiResponse<List<string>>.Ok(
            "Đã sinh danh sách IMEI chuẩn Luhn!",
            await _service.GeneratePreviewImeisAsync(request.VariantId, request.Count, ct)));

    [HttpPost("import")]
    public async Task<ActionResult<ApiResponse<ImportImeisResponseDto>>> ImportImeis(
        [FromBody] ImportImeisRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ImportImeisResponseDto>.Ok(
            $"Đã nhập kho {request.Quantity} IMEI cho biến thể #{request.VariantId}!",
            await _service.ImportStockWithImeisAsync(GetUserId(), request, ct)));

    [HttpPatch("{imeiId:long}/status")]
    public async Task<ActionResult<ApiResponse<AdminImeiItemDto>>> UpdateStatus(
        long imeiId, [FromBody] UpdateImeiStatusRequest request, CancellationToken ct) =>
        Ok(ApiResponse<AdminImeiItemDto>.Ok(
            "Đã cập nhật trạng thái IMEI!",
            await _service.UpdateImeiStatusAsync(GetUserId(), imeiId, request, ct)));

    [HttpGet("{imeiCode}/history")]
    public async Task<ActionResult<ApiResponse<List<ImeiHistoryItemDto>>>> GetHistory(
        string imeiCode, CancellationToken ct) =>
        Ok(ApiResponse<List<ImeiHistoryItemDto>>.Ok(
            await _service.GetImeiHistoryAsync(imeiCode, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
