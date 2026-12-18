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
    [EnableRateLimiting("order-checkout")]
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
