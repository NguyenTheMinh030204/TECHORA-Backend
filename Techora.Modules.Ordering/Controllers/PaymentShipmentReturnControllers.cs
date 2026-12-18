using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Techora.Modules.Ordering.Dtos;
using Techora.Modules.Ordering.Services;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Modules.Ordering.Controllers;

[ApiController]
[Authorize]
[Route("nextgen/api/v1/payments")]
[Route("api/v1/payments")]
public sealed class PaymentController : ControllerBase
{
    private readonly IPaymentService _service;
    private readonly IQrPaymentRealtimeBroadcaster _qrRealtime;

    public PaymentController(IPaymentService service, IQrPaymentRealtimeBroadcaster qrRealtime)
    {
        _service = service;
        _qrRealtime = qrRealtime;
    }

    [HttpPost("create-intent")]
    public async Task<ActionResult<ApiResponse<PaymentIntentResponseDto>>> CreateIntent(
        [FromBody] CreatePaymentIntentRequest request, CancellationToken ct) =>
        Ok(ApiResponse<PaymentIntentResponseDto>.Ok(
            "Tạo yêu cầu thanh toán thành công",
            await _service.CreatePaymentIntentAsync(GetUserId(), request, ct)));

    [HttpGet("qr/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<QrPaymentSessionDto>>> ScanQr(string token, CancellationToken ct) =>
        Ok(ApiResponse<QrPaymentSessionDto>.Ok(
            "Đã xác nhận quét mã QR thanh toán",
            await _service.ScanQrPaymentAsync(token, ct)));

    [HttpPost("qr/{token}/confirm")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<SimulateCallbackResponseDto>>> ConfirmQr(string token, CancellationToken ct) =>
        Ok(ApiResponse<SimulateCallbackResponseDto>.Ok(
            "Xác nhận thanh toán QR thành công",
            await _service.ConfirmQrPaymentAsync(token, ct)));

    [HttpPost("qr/{token}/cancel")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<SimulateCallbackResponseDto>>> CancelQr(
        string token, [FromQuery] string? reason = null, CancellationToken ct = default) =>
        Ok(ApiResponse<SimulateCallbackResponseDto>.Ok(
            "Đã hủy giao dịch thanh toán QR",
            await _service.CancelQrPaymentAsync(token, reason, ct)));

    [HttpGet("orders/{orderCode}/events")]
    [Authorize]
    public async Task StreamOrderPaymentEvents(string orderCode, CancellationToken ct)
    {
        await _service.EnsureCanSubscribeOrderPaymentAsync(GetUserId(), IsStaffOrAdmin(), orderCode, ct);

        Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        Response.Headers.CacheControl = "no-cache";
        Response.Headers.Connection = "keep-alive";
        Response.Headers["X-Accel-Buffering"] = "no";

        using var subscription = _qrRealtime.Subscribe(orderCode);
        await foreach (var frame in subscription.Reader.ReadAllAsync(ct))
        {
            await Response.WriteAsync(frame, ct);
            await Response.Body.FlushAsync(ct);
        }
    }

    [HttpPost("simulate-callback")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<SimulateCallbackResponseDto>>> SimulateCallback(
        [FromBody] SimulateCallbackRequest request, CancellationToken ct) =>
        Ok(ApiResponse<SimulateCallbackResponseDto>.Ok(
            "Xử lý callback thanh toán thành công",
            await _service.SimulateCallbackAsync(request, ct)));

    [HttpPost("{paymentId:long}/simulate-success")]
    public async Task<ActionResult<ApiResponse<SimulateCallbackResponseDto>>> SimulateSuccess(
        long paymentId, CancellationToken ct) =>
        Ok(ApiResponse<SimulateCallbackResponseDto>.Ok(
            "Giả lập thanh toán thành công",
            await _service.SimulateSuccessAsync(GetUserId(), IsStaffOrAdmin(), paymentId, ct)));

    [HttpPost("{paymentId:long}/simulate-failure")]
    public async Task<ActionResult<ApiResponse<SimulateCallbackResponseDto>>> SimulateFailure(
        long paymentId, [FromQuery] string reason = "Khách hàng hủy thanh toán", CancellationToken ct = default) =>
        Ok(ApiResponse<SimulateCallbackResponseDto>.Ok(
            "Giả lập thanh toán thất bại",
            await _service.SimulateFailureAsync(GetUserId(), IsStaffOrAdmin(), paymentId, reason, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }

    private bool IsStaffOrAdmin() =>
        User.IsInRole(SecurityConstants.RoleAdmin) || User.IsInRole(SecurityConstants.RoleStaff);
}

[ApiController]
[Authorize(Roles = $"{SecurityConstants.RoleStaff},{SecurityConstants.RoleAdmin}")]
[Route("nextgen/api/v1/admin/payments")]
[Route("api/v1/admin/payments")]
public sealed class AdminPaymentsController : ControllerBase
{
    private readonly IPaymentService _service;

    public AdminPaymentsController(IPaymentService service) => _service = service;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<AdminPaymentListResponseDto>>> GetPayments(
        [FromQuery] int page = 1,
        [FromQuery] int size = 10,
        [FromQuery] string? status = null,
        [FromQuery] string? method = null,
        [FromQuery] string? search = null,
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<AdminPaymentListResponseDto>.Ok(
            await _service.GetAdminPaymentsAsync(page, size, status, method, search, fromDate, toDate, ct)));

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<PaymentLedgerSummaryResponseDto>>> GetSummary(
        [FromQuery] DateOnly? fromDate = null,
        [FromQuery] DateOnly? toDate = null,
        CancellationToken ct = default) =>
        Ok(ApiResponse<PaymentLedgerSummaryResponseDto>.Ok(
            await _service.GetLedgerSummaryAsync(fromDate, toDate, ct)));
}

[ApiController]
[Route("nextgen/api/v1/shipments")]
[Route("api/v1/shipments")]
public sealed class ShipmentsController : ControllerBase
{
    private readonly IShipmentService _service;

    public ShipmentsController(IShipmentService service) => _service = service;

    [HttpGet("track/{trackingCode}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<ShipmentTrackResponseDto>>> Track(
        string trackingCode, [FromQuery] string? phone = null, CancellationToken ct = default) =>
        Ok(ApiResponse<ShipmentTrackResponseDto>.Ok(
            "Tra cứu thông tin vận đơn thành công",
            await _service.TrackShipmentAsync(trackingCode, phone, ct)));
}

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

[ApiController]
[Authorize]
[Route("nextgen/api/v1/returns")]
[Route("api/v1/returns")]
public sealed class ReturnsController : ControllerBase
{
    private readonly IReturnService _service;

    public ReturnsController(IReturnService service) => _service = service;

    [HttpGet("my-returns")]
    public async Task<ActionResult<ApiResponse<List<AdminReturnItemResponseDto>>>> GetMyReturns(CancellationToken ct) =>
        Ok(ApiResponse<List<AdminReturnItemResponseDto>>.Ok(
            "Lấy danh sách yêu cầu đổi trả thành công!",
            await _service.GetMyReturnsAsync(GetUserId(), ct)));

    [HttpPost]
    public async Task<ActionResult<ApiResponse<CreateReturnResponseDto>>> CreateReturn(
        [FromBody] CreateReturnRequest request, CancellationToken ct) =>
        StatusCode(
            StatusCodes.Status201Created,
            ApiResponse<CreateReturnResponseDto>.Created(
                "Gửi yêu cầu đổi trả thành công! Nhân viên CSKH sẽ liên hệ hướng dẫn gửi hàng.",
                await _service.CreateReturnAsync(GetUserId(), request, ct)));

    private long GetUserId()
    {
        var raw = User.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id) ? id : throw AppException.Unauthorized("Phiên đăng nhập không hợp lệ.");
    }
}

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
