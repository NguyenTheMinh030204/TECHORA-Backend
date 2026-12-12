using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Techora.Infrastructure.Persistence;
using Techora.Infrastructure.Persistence.Entities;
using Techora.Modules.Commerce.Services;
using Techora.Modules.Ordering.Dtos;
using Techora.Shared.Exceptions;

namespace Techora.Modules.Ordering.Services;

public interface IPaymentService
{
    Task<PaymentIntentResponseDto> CreatePaymentIntentAsync(
        long userId, CreatePaymentIntentRequest request, CancellationToken ct);
    Task<SimulateCallbackResponseDto> SimulateCallbackAsync(SimulateCallbackRequest request, CancellationToken ct);
    Task<SimulateCallbackResponseDto> SimulateSuccessAsync(long userId, bool isStaffOrAdmin, long paymentId, CancellationToken ct);
    Task<SimulateCallbackResponseDto> SimulateFailureAsync(
        long userId, bool isStaffOrAdmin, long paymentId, string reason, CancellationToken ct);
    Task<AdminPaymentListResponseDto> GetAdminPaymentsAsync(
        int page, int size, string? status, string? method, string? search, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct);
    Task<PaymentLedgerSummaryResponseDto> GetLedgerSummaryAsync(DateOnly? fromDate, DateOnly? toDate, CancellationToken ct);
}

public sealed class PaymentService : IPaymentService
{
    private const int PaymentExpiryMinutes = 30;
    private readonly TechoraDbContext _db;
    private readonly IStockReservationService _stockReservation;

    public PaymentService(TechoraDbContext db, IStockReservationService stockReservation)
    {
        _db = db;
        _stockReservation = stockReservation;
    }

    public async Task<PaymentIntentResponseDto> CreatePaymentIntentAsync(
        long userId, CreatePaymentIntentRequest request, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.OrderId == request.OrderId!.Value, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.UserId != userId)
        {
            throw AppException.Forbidden("Bạn không có quyền thanh toán đơn hàng này.");
        }

        if (order.Status == "CANCELLED")
        {
            throw AppException.BadRequest("Đơn hàng đã bị hủy, không thể tạo giao dịch thanh toán.", "ERR_ORDER_INVALID_STATE");
        }

        var method = request.PaymentMethod!.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;
        var existingPending = order.Payments
            .OrderByDescending(p => p.PaymentId)
            .FirstOrDefault(p => p.Status == "PENDING" && p.PaymentMethod == method);

        PaymentEntity payment;
        if (existingPending is not null)
        {
            payment = existingPending;
        }
        else
        {
            var txRef = $"PAY-{order.OrderCode}-{RandomNumberGenerator.GetInt32(1000, 9999)}";
            payment = new PaymentEntity
            {
                OrderId = order.OrderId,
                PaymentMethod = method,
                PaymentProvider = method == "COD" ? "TECHORA_COD" : "VIETQR_BANK",
                Amount = order.FinalAmount,
                TransactionRef = txRef,
                Status = "PENDING",
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Payments.Add(payment);
            await _db.SaveChangesAsync(ct);
        }

        var expiresAt = order.CreatedAt.AddMinutes(PaymentExpiryMinutes);
        var remainingSeconds = Math.Max(0, (long)(expiresAt - now).TotalSeconds);
        var isCod = method == "COD";
        var transferContent = isCod ? null : $"TECHORA {order.OrderCode}";
        var qrContent = isCod
            ? null
            : $"https://img.vietqr.io/image/MB-0987654321-compact2.png?amount={order.FinalAmount:0}&addInfo={Uri.EscapeDataString(transferContent!)}&accountName=TECHORA%20VIETNAM";

        return new PaymentIntentResponseDto(
            payment.PaymentId,
            order.OrderId,
            order.OrderCode,
            method,
            payment.Amount,
            payment.Status,
            payment.TransactionRef,
            isCod ? null : "MB Bank (Ngân hàng Quân Đội)",
            isCod ? null : "0987654321",
            isCod ? null : "CONG TY TNHH TECHORA VIETNAM",
            isCod ? null : "Chi nhánh TP.HCM",
            transferContent,
            qrContent,
            isCod
                ? "Đơn hàng COD sẽ được thanh toán khi nhận hàng."
                : $"Vui lòng chuyển khoản đúng nội dung '{transferContent}' trong vòng 30 phút.",
            isCod ? null : expiresAt,
            isCod ? null : OrderStateMachine.FormatIsoUtc(expiresAt),
            isCod ? null : remainingSeconds,
            OrderStateMachine.FormatIsoUtc(now),
            DemoEnabled: true,
            payment.CreatedAt);
    }

    public async Task<SimulateCallbackResponseDto> SimulateCallbackAsync(SimulateCallbackRequest request, CancellationToken ct)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.TransactionRef == request.TransactionRef!.Trim(), ct)
            ?? throw AppException.NotFound("Không tìm thấy giao dịch thanh toán.", "ERR_PAYMENT_NOT_FOUND");

        var isSuccess = string.Equals(request.Status, "PAID", StringComparison.OrdinalIgnoreCase)
            || string.Equals(request.Status, "SUCCESS", StringComparison.OrdinalIgnoreCase);

        return isSuccess
            ? await MarkPaymentSuccessAsync(payment, ct)
            : await MarkPaymentFailureAsync(payment, request.Reason ?? "Thanh toán thất bại", ct);
    }

    public async Task<SimulateCallbackResponseDto> SimulateSuccessAsync(
        long userId, bool isStaffOrAdmin, long paymentId, CancellationToken ct)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct)
            ?? throw AppException.NotFound("Không tìm thấy giao dịch thanh toán.", "ERR_PAYMENT_NOT_FOUND");

        if (!isStaffOrAdmin && payment.Order.UserId != userId)
        {
            throw AppException.Forbidden("Bạn không có quyền cập nhật giao dịch này.");
        }

        return await MarkPaymentSuccessAsync(payment, ct);
    }

    public async Task<SimulateCallbackResponseDto> SimulateFailureAsync(
        long userId, bool isStaffOrAdmin, long paymentId, string reason, CancellationToken ct)
    {
        var payment = await _db.Payments
            .Include(p => p.Order)
            .FirstOrDefaultAsync(p => p.PaymentId == paymentId, ct)
            ?? throw AppException.NotFound("Không tìm thấy giao dịch thanh toán.", "ERR_PAYMENT_NOT_FOUND");

        if (!isStaffOrAdmin && payment.Order.UserId != userId)
        {
            throw AppException.Forbidden("Bạn không có quyền cập nhật giao dịch này.");
        }

        return await MarkPaymentFailureAsync(payment, reason, ct);
    }

    public async Task<AdminPaymentListResponseDto> GetAdminPaymentsAsync(
        int page, int size, string? status, string? method, string? search, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Payments
            .AsNoTracking()
            .Include(p => p.Order)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(p => p.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(method) && !method.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var m = method.Trim().ToUpperInvariant();
            query = query.Where(p => p.PaymentMethod == m);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(p =>
                p.TransactionRef.ToLower().Contains(kw)
                || p.Order.OrderCode.ToLower().Contains(kw)
                || p.Order.RecipientName.ToLower().Contains(kw));
        }

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt <= end);
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(p => p.CreatedAt)
            .ThenByDescending(p => p.PaymentId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var summary = await GetLedgerSummaryAsync(fromDate, toDate, ct);
        var totalPages = (int)Math.Ceiling(total / (double)safeSize);

        return new AdminPaymentListResponseDto
        {
            Content = rows.Select(p => new AdminPaymentItemResponseDto(
                p.PaymentId,
                p.OrderId,
                p.Order.OrderCode,
                p.Order.RecipientName,
                p.PaymentMethod,
                p.PaymentProvider,
                p.Amount,
                p.TransactionRef,
                p.Status,
                OrderStateMachine.FormatIsoUtc(p.PaidAt),
                OrderStateMachine.FormatIsoUtc(p.CreatedAt))).ToList(),
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            Summary = summary
        };
    }

    public async Task<PaymentLedgerSummaryResponseDto> GetLedgerSummaryAsync(
        DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var query = _db.Payments.AsNoTracking().AsQueryable();
        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt >= start);
        }
        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(p => p.CreatedAt <= end);
        }

        var rows = await query.Select(p => new { p.Status, p.Amount }).ToListAsync(ct);

        return new PaymentLedgerSummaryResponseDto(
            rows.Where(r => r.Status == "PAID").Sum(r => r.Amount),
            rows.Where(r => r.Status == "PENDING").Sum(r => r.Amount),
            rows.Where(r => r.Status == "REFUNDED").Sum(r => r.Amount),
            rows.LongCount(r => r.Status == "PAID"),
            rows.LongCount(r => r.Status == "PENDING"),
            rows.LongCount(r => r.Status == "FAILED"),
            rows.LongCount(r => r.Status == "REFUNDED"));
    }

    private async Task<SimulateCallbackResponseDto> MarkPaymentSuccessAsync(PaymentEntity payment, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var order = payment.Order;

        if (payment.Status != "PAID")
        {
            payment.Status = "PAID";
            payment.PaidAt = now;
            payment.UpdatedAt = now;

            order.PaymentStatus = "PAID";
            if (order.Status == "PENDING_PAYMENT")
            {
                OrderStateMachine.TransitionOrder(_db, order, "WAITING_CONFIRMATION", null, "Thanh toán trực tuyến thành công", now);
            }

            OrderStateMachine.EnqueueOutbox(
                _db, "Payment", payment.PaymentId.ToString(), "PAYMENT_SUCCEEDED", "techora.payments.events",
                new { payment.PaymentId, order.OrderId, order.OrderCode, payment.Amount }, now);

            await _db.SaveChangesAsync(ct);
        }

        return new SimulateCallbackResponseDto(
            payment.PaymentId,
            order.OrderId,
            order.OrderCode,
            payment.TransactionRef,
            payment.Status,
            order.Status,
            "Thanh toán thành công!");
    }

    private async Task<SimulateCallbackResponseDto> MarkPaymentFailureAsync(
        PaymentEntity payment, string reason, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var order = payment.Order;

        payment.Status = "FAILED";
        payment.UpdatedAt = now;

        if (order.Status == "PENDING_PAYMENT")
        {
            order.PaymentStatus = "FAILED";
            order.CancelReason = reason;
            await _stockReservation.ReleaseStockForOrderAsync(order.OrderId, reason, ct);
            OrderStateMachine.TransitionOrder(_db, order, "CANCELLED", null, $"Thanh toán thất bại: {reason}", now);
        }

        await _db.SaveChangesAsync(ct);

        return new SimulateCallbackResponseDto(
            payment.PaymentId,
            order.OrderId,
            order.OrderCode,
            payment.TransactionRef,
            payment.Status,
            order.Status,
            $"Thanh toán thất bại: {reason}");
    }
}
