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
[Route("nextgen/api/v1/admin/orders")]
[Route("api/v1/admin/orders")]
[Route("admin/orders")]
public sealed class AdminOrdersController : ControllerBase
{
    private readonly IOrdersService _service;

    public AdminOrdersController(IOrdersService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminOrderListResponseDto>>> GetAdminOrders(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? status = "ALL",
        [FromQuery] string? paymentStatus = "ALL",
        [FromQuery] string? search = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminOrderListResponseDto>.Ok(
            "Lấy danh sách đơn hàng quản trị thành công",
            await _service.GetAdminOrdersAsync(page, size, status, paymentStatus, search, fromDate, toDate, ct)));

    [HttpPost("{id:long}/confirm")]
    public async Task<ActionResult<ApiResponse<ConfirmOrderResponseDto>>> ConfirmOrder(
        long id, [FromBody] ConfirmOrderRequest request, CancellationToken ct)
    {
        var resp = await _service.ConfirmOrderAsync(GetUserId(), id, request, ct);
        return Ok(ApiResponse<ConfirmOrderResponseDto>.Ok(
            $"Đã duyệt xác nhận đơn hàng {resp.OrderCode} và tự động tạo vận đơn giao hàng!",
            resp));
    }

    [HttpGet("{id:long}/imei-requirements")]
    public async Task<ActionResult<ApiResponse<List<OrderItemImeiRequirementDto>>>> GetOrderImeiRequirements(
        long id, CancellationToken ct) =>
        Ok(ApiResponse<List<OrderItemImeiRequirementDto>>.Ok(
            await _service.GetOrderImeiRequirementsAsync(id, ct)));

    [HttpPost("{id:long}/prepare")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> PrepareOrder(
        long id, [FromBody] PrepareOrderRequest? request, CancellationToken ct) =>
        Ok(ApiResponse<OrderDetailResponseDto>.Ok(
            "Đã chuyển đơn hàng sang trạng thái Đang chuẩn bị hàng và đẩy sang Vận đơn!",
            await _service.PrepareOrderAsync(GetUserId(), id, request, ct)));

    [HttpPost("{id:long}/pack-export")]
    public async Task<ActionResult<ApiResponse<PackExportOrderResponseDto>>> PackExportOrder(
        long id, [FromBody] PackExportOrderRequest? request, CancellationToken ct) =>
        Ok(ApiResponse<PackExportOrderResponseDto>.Ok(
            "Đã hoàn tất đóng gói, lập phiếu xuất kho MB03 và bàn giao đơn vị vận chuyển thành công!",
            await _service.PackAndExportOrderAsync(GetUserId(), id, request ?? new PackExportOrderRequest(), ct)));

    [HttpPost("{id:long}/confirm-payment")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> ConfirmPayment(
        long id, [FromQuery] string? note = null, CancellationToken ct = default) =>
        Ok(ApiResponse<OrderDetailResponseDto>.Ok(
            "Đã xác nhận nhận tiền chuyển khoản cho đơn hàng thành công!",
            await _service.ConfirmOrderPaymentAsync(GetUserId(), id, note, ct)));

    [HttpPost("{id:long}/resolve-refund")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> ResolveRefund(
        long id, [FromBody] ResolveRefundRequest? request, CancellationToken ct)
    {
        var safeReq = request ?? new ResolveRefundRequest(Approved: true);
        var approved = safeReq.Approved ?? true;
        var msg = approved
            ? "Đã xác nhận hoàn tiền cho khách hàng thành công!"
            : "Đã đóng yêu cầu hoàn tiền (không ghi nhận giao dịch chuyển khoản)!";
        return Ok(ApiResponse<OrderDetailResponseDto>.Ok(msg, await _service.ResolveOrderRefundAsync(GetUserId(), id, safeReq, ct)));
    }

    [HttpPost("{id:long}/receive-return")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> ReceiveReturn(
        long id, [FromQuery] string? note = null, [FromQuery] string condition = "INTACT", CancellationToken ct = default)
    {
        var isDamaged = string.Equals(condition, "DAMAGED", StringComparison.OrdinalIgnoreCase);
        var msg = isDamaged
            ? "Đã ghi nhận biên bản MB04 chuyển kho kiểm định/thanh lý và cập nhật Đã hủy đơn!"
            : "Đã tiếp nhận kiện hàng nguyên vẹn (MB04), cộng lại tồn khả dụng và cập nhật Đã hủy đơn!";
        return Ok(ApiResponse<OrderDetailResponseDto>.Ok(msg, await _service.ReceiveReturnOrderAsync(GetUserId(), id, note, condition, ct)));
    }

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}
