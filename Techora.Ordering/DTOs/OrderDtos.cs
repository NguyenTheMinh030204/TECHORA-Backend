using System.ComponentModel.DataAnnotations;
using Techora.Commerce.DTOs;
using Techora.Shared.Contracts;

namespace Techora.Ordering.DTOs;

public sealed record OrderItemRequest(
    [Required(ErrorMessage = "Mã biến thể (variantId) không được để trống")]
    long? VariantId,
    [Required(ErrorMessage = "Số lượng không được để trống")]
    [Range(1, 1000, ErrorMessage = "Số lượng phải lớn hơn 0")]
    int? Quantity);

public sealed record CreateOrderRequest(
    [Required(ErrorMessage = "Tên người nhận không được để trống")]
    string? RecipientName,
    [Required(ErrorMessage = "Số điện thoại người nhận không được để trống")]
    string? RecipientPhone,
    [Required(ErrorMessage = "Địa chỉ nhận hàng không được để trống")]
    string? ShippingAddress,
    string? PaymentMethod = "COD",
    string? ShippingMethod = "standard",
    decimal? ShippingFee = null,
    decimal? ExpectedTotalAmount = null,
    string? VoucherCode = null,
    string? Note = null,
    bool BuyNow = false,
    [Required(ErrorMessage = "Danh sách sản phẩm không được để trống")]
    [MinLength(1, ErrorMessage = "Danh sách sản phẩm không được để trống")]
    List<OrderItemRequest>? Items = null);

public sealed record BankInfoRequest(
    string? BankName,
    string? BankAccountNumber,
    string? BankAccountHolder);

public sealed record CancelOrderRequest(
    [Required(ErrorMessage = "Lý do hủy đơn hàng không được để trống")]
    string? Reason,
    BankInfoRequest? BankInfo = null);

public sealed record ConfirmOrderRequest(
    [Required(ErrorMessage = "Đơn vị vận chuyển không được để trống")]
    string? Carrier,
    string? Note = null);

public sealed record PackExportItemImeiRequest(
    long VariantId,
    List<string> ImeiCodes);

public sealed record PrepareOrderRequest(
    string? Note = null,
    List<PackExportItemImeiRequest>? ItemImeis = null);

public sealed record OrderItemImeiRequirementDto(
    long OrderItemId,
    long VariantId,
    string ProductName,
    string Sku,
    int Quantity,
    bool TrackImei,
    List<string> AssignedImeis,
    List<string> AvailableImeis,
    decimal UnitPrice = 0,
    string? Color = null,
    string? Rom = null);

public sealed record PackExportOrderRequest(
    string? Note = null,
    List<PackExportItemImeiRequest>? ItemImeis = null);

public sealed record ResolveRefundRequest(
    bool? Approved = true,
    string? TransactionRef = null,
    string? Note = null);

public sealed record CreateOrderResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    decimal Subtotal,
    decimal VoucherDiscount,
    decimal ShippingFee,
    decimal TotalAmount,
    string PaymentMethod,
    string PaymentStatus,
    int ItemsCount,
    string? PaymentDeadline,
    long? RemainingSeconds,
    string CreatedAt);

public sealed record OrderItemResponseDto(
    long OrderItemId,
    long VariantId,
    long ProductId,
    string ProductName,
    string Sku,
    string? Color,
    string? Rom,
    string? ImageUrl,
    decimal UnitPrice,
    int Quantity,
    decimal LineTotal,
    List<string>? ImeiCodes = null);

public sealed record OrderStatusHistoryResponseDto(
    long HistoryId,
    string? FromStatus,
    string ToStatus,
    string? Reason,
    string ChangedBy,
    string CreatedAt);

public sealed record OrderDetailResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    string RecipientName,
    string RecipientPhone,
    string ShippingAddress,
    string? Note,
    string PaymentMethod,
    string PaymentStatus,
    string? PaymentDeadline,
    long? RemainingSeconds,
    decimal Subtotal,
    decimal VoucherDiscount,
    decimal ShippingFee,
    decimal TotalAmount,
    string? Carrier,
    string? TrackingCode,
    string? CancelReason,
    string? RefundBankName,
    string? RefundAccountNumber,
    string? RefundAccountHolder,
    string? RefundTransactionRef,
    string? RefundedAt,
    long? ReturnId,
    string? ReturnStatus,
    string? ReturnReason,
    string? ReturnRejectReason,
    string? ReturnInspectionResult,
    decimal? ReturnRefundAmount,
    string CreatedAt,
    string UpdatedAt,
    string? CompletedAt,
    List<OrderItemResponseDto> Items,
    List<OrderStatusHistoryResponseDto> StatusHistory);

public sealed record MyOrderItemResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    string PaymentMethod,
    string PaymentStatus,
    decimal TotalAmount,
    int ItemsCount,
    string? FirstItemName,
    string? FirstItemImage,
    string CreatedAt,
    string? RecipientName = null,
    string? RecipientPhone = null,
    string? ShippingAddress = null,
    string? UpdatedAt = null,
    string? CompletedAt = null,
    List<OrderItemResponseDto>? Items = null,
    List<OrderStatusHistoryResponseDto>? StatusHistory = null);

public sealed record CancelOrderResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    string PaymentStatus,
    string CancelReason,
    bool StockReleased,
    string CancelledAt);

public sealed record AdminOrderItemResponseDto(
    long OrderId,
    string OrderCode,
    string CustomerName,
    string CustomerPhone,
    string Status,
    string PaymentMethod,
    string PaymentStatus,
    decimal TotalAmount,
    int ItemsCount,
    string? Carrier,
    string? TrackingCode,
    string CreatedAt);

public sealed class AdminOrderListResponseDto : PageResponse<AdminOrderItemResponseDto>
{
    public Dictionary<string, long> StatusCounts { get; init; } = [];
}

public sealed record ConfirmOrderResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    long ShipmentId,
    string Carrier,
    string TrackingCode,
    string ConfirmedAt);

public sealed record PackExportOrderResponseDto(
    long OrderId,
    string OrderCode,
    string Status,
    string? TrackingCode,
    List<ExportedStockItemDto> ExportedItems,
    string ExportedAt);
