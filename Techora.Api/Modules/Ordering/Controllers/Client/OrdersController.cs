using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Techora.Ordering.DTOs;
using Techora.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Api.Modules.Ordering.Controllers.Client;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/orders")]
[Route("api/v1/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrdersService _service;

    public OrdersController(IOrdersService service) => _service = service;

    [HttpPost]
    [EnableRateLimiting("order-checkout")]
    public async Task<ActionResult<ApiResponse<CreateOrderResponseDto>>> CreateOrder(
        [FromHeader(Name = "Idempotency-Key")] string? idempotencyKey,
        [FromBody] CreateOrderRequest request,
        CancellationToken ct)
    {
        var data = await _service.CreateOrderAsync(GetUserId(), request, idempotencyKey, ct);
        return StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreateOrderResponseDto>.Created(
                $"Đơn hàng #{data.OrderCode} đã được khởi tạo thành công! Tồn kho đã được giữ chỗ an toàn.",
                data));
    }

    [HttpGet("my-orders")]
    public async Task<ActionResult<ApiResponse<PageResponse<MyOrderItemResponseDto>>>> GetMyOrders(
        [FromQuery] int page = 1,
        [FromQuery] int size = 5,
        [FromQuery] string? status = "ALL",
        CancellationToken ct = default) =>
        Ok(ApiResponse<PageResponse<MyOrderItemResponseDto>>.Ok(
            "Lấy danh sách đơn hàng cá nhân thành công",
            await _service.GetMyOrdersAsync(GetUserId(), page, size, status, ct)));

    [HttpGet("{orderCode}")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> GetOrderDetail(
        string orderCode, CancellationToken ct) =>
        Ok(ApiResponse<OrderDetailResponseDto>.Ok(
            "Truy vấn thông tin chi tiết đơn hàng thành công",
            await _service.GetOrderDetailAsync(GetUserId(), IsStaffOrAdmin(), orderCode, ct)));

    [HttpPost("{orderCode}/cancel")]
    public async Task<ActionResult<ApiResponse<CancelOrderResponseDto>>> CancelOrder(
        string orderCode, [FromBody] CancelOrderRequest request, CancellationToken ct) =>
        Ok(ApiResponse<CancelOrderResponseDto>.Ok(
            "Đơn hàng đã được hủy thành công! Tồn kho giữ chỗ đã được giải phóng hoàn toàn.",
            await _service.CancelOrderAsync(GetUserId(), IsStaffOrAdmin(), orderCode, request, ct)));

    [HttpPost("{id:long}/notify-payment")]
    public async Task<ActionResult<ApiResponse<OrderDetailResponseDto>>> NotifyPayment(
        long id, [FromQuery] string? note = null, CancellationToken ct = default) =>
        Ok(ApiResponse<OrderDetailResponseDto>.Ok(
            "Đã tiếp nhận thông báo chuyển khoản thành công! Nhân viên sẽ kiểm tra và xác nhận đơn hàng.",
            await _service.CustomerNotifyPaymentAsync(GetUserId(), id, note, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }

    private bool IsStaffOrAdmin() =>
        User.IsInRole(SecurityConstants.RoleAdmin) || User.IsInRole(SecurityConstants.RoleStaff);
}
