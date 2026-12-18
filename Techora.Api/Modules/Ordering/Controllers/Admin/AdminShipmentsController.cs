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
[Route("nextgen/api/v1/admin/shipments")]
[Route("api/v1/admin/shipments")]
public sealed class AdminShipmentsController : ControllerBase
{
    private readonly IShipmentService _service;

    public AdminShipmentsController(IShipmentService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PageResponse<AdminShipmentItemResponseDto>>>> GetAdminShipments(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? carrier = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<AdminShipmentItemResponseDto>>.Ok(
            await _service.GetAdminShipmentsAsync(page, size, carrier, status, search, ct)));

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<Dictionary<string, long>>>> GetSummary(CancellationToken ct) =>
        Ok(ApiResponse<Dictionary<string, long>>.Ok(await _service.GetAdminShipmentSummaryAsync(ct)));

    [HttpPut("{id:long}/status")]
    public async Task<ActionResult<ApiResponse<ShipmentStatusSyncResponseDto>>> UpdateStatus(
        long id, [FromBody] ShipmentStatusUpdateRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ShipmentStatusSyncResponseDto>.Ok(
            "Cập nhật tiến trình vận đơn thành công. Trạng thái Đơn hàng đã được tự động đồng bộ!",
            await _service.UpdateShipmentStatusAsync(GetUserId(), id, request, ct)));

    [HttpPost("{id:long}/fail-delivery")]
    public async Task<ActionResult<ApiResponse<ShipmentFailDeliveryResponseDto>>> FailDelivery(
        long id, [FromBody] ShipmentFailDeliveryRequest request, CancellationToken ct) =>
        Ok(ApiResponse<ShipmentFailDeliveryResponseDto>.Ok(
            "Đã ghi nhận giao hàng thất bại. Đơn hàng đã chuyển sang trạng thái Đang hoàn về, chờ kho xác nhận nhập lại tồn kho.",
            await _service.FailDeliveryAsync(GetUserId(), id, request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
