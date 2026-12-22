using System.ComponentModel.DataAnnotations;
using Techora.Shared.Contracts;

namespace Techora.Ordering.DTOs;

// DTO Thanh toán
public sealed record CreatePaymentIntentRequest(
    [Required(ErrorMessage = "orderId không được để trống")]
    long? OrderId,
    [Required(ErrorMessage = "Phương thức thanh toán không được để trống")]
    string? PaymentMethod,
    string? Note = null);

public sealed record SimulateCallbackRequest(
    [Required(ErrorMessage = "transactionRef không được để trống")]
    string? TransactionRef,
    [Required(ErrorMessage = "Trạng thái không được để trống")]
    string? Status,
    string? Reason = null);

public sealed record PaymentIntentResponseDto(
    long PaymentId,
    long OrderId,
    string OrderCode,
    string PaymentMethod,
    decimal Amount,
    string Status,
    string TransactionRef,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountName,
    string? BankBranch,
    string? TransferContent,
    string? QrContent,
    string Message,
    DateTime? ExpiresAt,
    string? PaymentDeadline,
    long? RemainingSeconds,
    string ServerTime,
    bool DemoEnabled,
    DateTime CreatedAt,
    string? QrToken = null,
    bool QrScanned = false,
    string? QrScannedAt = null);

public sealed record QrPaymentSessionDto(
    long PaymentId,
    long OrderId,
    string OrderCode,
    string RecipientName,
    decimal Amount,
    string PaymentStatus,
    string OrderStatus,
    bool QrScanned,
    string? QrScannedAt,
    string? ExpiresAt,
    string Message);

public sealed record SimulateCallbackResponseDto(
    long PaymentId,
    long OrderId,
    string OrderCode,
    string TransactionRef,
    string PaymentStatus,
    string OrderStatus,
    string Message);

public sealed record AdminPaymentItemResponseDto(
    long PaymentId,
    long OrderId,
    string OrderCode,
    string CustomerName,
    string PaymentMethod,
    string? PaymentProvider,
    decimal Amount,
    string TransactionRef,
    string Status,
    string? PaidAt,
    string CreatedAt);

public sealed record PaymentLedgerSummaryResponseDto(
    decimal TotalPaidAmount,
    decimal TotalPendingAmount,
    decimal TotalRefundedAmount,
    long PaidCount,
    long PendingCount,
    long FailedCount,
    long RefundedCount);

public sealed class AdminPaymentListResponseDto : PageResponse<AdminPaymentItemResponseDto>
{
    public PaymentLedgerSummaryResponseDto Summary { get; init; } = new(0, 0, 0, 0, 0, 0, 0);
}

// DTO Vận chuyển
public sealed record ShipmentStatusUpdateRequest(
    [Required(ErrorMessage = "Trạng thái không được để trống")]
    string? Status,
    string? Note = null,
    bool? CodCollected = null);

public sealed record ShipmentFailDeliveryRequest(
    [Required(ErrorMessage = "Lý do giao hàng thất bại không được để trống")]
    string? FailReason,
    string? Note = null);

public sealed record ShipmentTimelineItemDto(
    string Status,
    string Description,
    string Timestamp);

public sealed record ShipmentTrackItemDto(
    string ProductName,
    string Sku,
    int Quantity);

public sealed record ShipmentTrackResponseDto(
    long ShipmentId,
    string TrackingCode,
    string Carrier,
    string Status,
    string OrderCode,
    string OrderStatus,
    string? RecipientName,
    string? EstimatedDelivery,
    string? ShippedAt,
    string? DeliveredAt,
    List<ShipmentTrackItemDto> Items,
    List<ShipmentTimelineItemDto> Timeline);

public sealed record AdminShipmentItemResponseDto(
    long ShipmentId,
    long OrderId,
    string OrderCode,
    string TrackingCode,
    string Carrier,
    string Status,
    string OrderStatus,
    string? RecipientName,
    string? RecipientPhone,
    string? ShippingAddress,
    decimal CodAmount,
    string? EstimatedDelivery,
    string? ShippedAt,
    string? DeliveredAt,
    string? FailReason,
    string CreatedAt,
    List<string>? ImeiCodes = null);

public sealed record ShipmentStatusSyncResponseDto(
    long ShipmentId,
    string TrackingCode,
    string ShipmentStatus,
    long OrderId,
    string OrderCode,
    string OrderStatus,
    string PaymentStatus,
    string UpdatedAt);

public sealed record ShipmentFailDeliveryResponseDto(
    long ShipmentId,
    string TrackingCode,
    string ShipmentStatus,
    long OrderId,
    string OrderCode,
    string OrderStatus,
    string FailReason,
    string UpdatedAt);

// DTO Đổi trả & Hoàn tiền
public sealed record ReturnItemRequest(long OrderItemId, int Quantity);

public sealed record CreateReturnRequest(
    [Required(ErrorMessage = "Mã đơn hàng không được để trống!")]
    long? OrderId,
    [Required(ErrorMessage = "Lý do đổi trả không được để trống!")]
    [MinLength(10, ErrorMessage = "Lý do đổi trả phải có tối thiểu 10 ký tự!")]
    string? Reason,
    [Required(ErrorMessage = "Cần cung cấp tối thiểu 1 hình ảnh chứng minh lỗi sản phẩm!")]
    [MinLength(1, ErrorMessage = "Cần cung cấp tối thiểu 1 hình ảnh chứng minh lỗi sản phẩm!")]
    List<string>? EvidenceImages,
    List<string>? EvidenceUploadIds = null,
    BankInfoRequest? BankInfo = null,
    List<ReturnItemRequest>? Items = null);

public sealed record RestockItemRequest(long VariantId, int Quantity, bool Intact = true);

public sealed record InspectReturnRequest(
    [Required(ErrorMessage = "Trạng thái thẩm định không được để trống!")]
    string? Status,
    [Required(ErrorMessage = "Kết quả giám định không được để trống!")]
    string? InspectionResult,
    decimal? RefundAmount = null,
    List<RestockItemRequest>? RestockItems = null,
    string? RejectReason = null);

public sealed record CreateReturnResponseDto(
    long ReturnId,
    long OrderId,
    string OrderCode,
    string Status,
    string Reason,
    string CreatedAt);

public sealed record AdminReturnItemResponseDto(
    long ReturnId,
    long OrderId,
    string OrderCode,
    string CustomerName,
    string Reason,
    string Status,
    decimal? RefundAmount,
    List<string> EvidenceImages,
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder,
    string? InspectionResult,
    string? RejectReason,
    string? InspectedAt,
    string? ApprovedAt,
    string CreatedAt);

public sealed class AdminReturnListResponseDto : PageResponse<AdminReturnItemResponseDto>
{
    public Dictionary<string, long> StatusCounts { get; init; } = [];
}

public sealed record InspectReturnResponseDto(
    long ReturnId,
    long OrderId,
    string OrderCode,
    string Status,
    string InspectionResult,
    decimal? RefundAmount,
    string? RejectReason,
    int RestockedCount,
    string UpdatedAt);
