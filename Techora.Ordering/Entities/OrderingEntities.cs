using Techora.Identity.Entities;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;

namespace Techora.Ordering.Entities;

public sealed class OrderEntity
{
    public long OrderId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public long? VoucherId { get; set; }
    public VoucherEntity? Voucher { get; set; }

    public string OrderCode { get; set; } = string.Empty;
    public string? IdempotencyKey { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal ShippingFee { get; set; }
    public decimal FinalAmount { get; set; }

    public string Status { get; set; } = "WAITING_CONFIRMATION";
    public string PaymentMethod { get; set; } = "COD";
    public string PaymentStatus { get; set; } = "UNPAID";

    public string ShippingAddress { get; set; } = string.Empty;
    public string RecipientName { get; set; } = string.Empty;
    public string RecipientPhone { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? CancelReason { get; set; }

    public string? RefundBankName { get; set; }
    public string? RefundAccountNumber { get; set; }
    public string? RefundAccountHolder { get; set; }
    public string? RefundTransactionRef { get; set; }
    public DateTime? RefundedAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public long Version { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<OrderItemEntity> Items { get; set; } = new List<OrderItemEntity>();
    public ICollection<OrderStatusHistoryEntity> StatusHistory { get; set; } = new List<OrderStatusHistoryEntity>();
    public ICollection<PaymentEntity> Payments { get; set; } = new List<PaymentEntity>();
    public ICollection<ShipmentEntity> Shipments { get; set; } = new List<ShipmentEntity>();
    public ICollection<ReturnRequestEntity> ReturnRequests { get; set; } = new List<ReturnRequestEntity>();
}

public sealed class OrderItemEntity
{
    public long OrderItemId { get; set; }
    public long OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;

    public string SkuSnapshot { get; set; } = string.Empty;
    public string ProductNameSnapshot { get; set; } = string.Empty;
    public string? ColorSnapshot { get; set; }
    public string? RomSnapshot { get; set; }
    public string? ImageUrl { get; set; }

    public decimal Price { get; set; }
    public int Quantity { get; set; }
    public decimal TotalPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class OrderStatusHistoryEntity
{
    public long HistoryId { get; set; }
    public long OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;
    public long? ChangedByUserId { get; set; }
    public UserEntity? ChangedBy { get; set; }

    public string? PreviousStatus { get; set; }
    public string NewStatus { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class PaymentEntity
{
    public long PaymentId { get; set; }
    public long OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;

    public string PaymentMethod { get; set; } = "COD";
    public string? PaymentProvider { get; set; }
    public decimal Amount { get; set; }
    public string TransactionRef { get; set; } = string.Empty;
    public string Status { get; set; } = "PENDING"; // PENDING | PAID | FAILED | REFUNDED
    public DateTime? PaidAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ShipmentEntity
{
    public long ShipmentId { get; set; }
    public long OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;
    public long? UpdatedByUserId { get; set; }
    public UserEntity? UpdatedBy { get; set; }

    public string TrackingNumber { get; set; } = string.Empty;
    public string CarrierName { get; set; } = "GHN";
    public string ShippingStatus { get; set; } = "READY_TO_PICK";
    public DateTime? EstimatedDelivery { get; set; }
    public DateTime? ShippedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? FailReason { get; set; }
    public string? Notes { get; set; }

    public string? RecipientName { get; set; }
    public string? RecipientPhone { get; set; }
    public string? ShippingAddress { get; set; }
    public decimal CodAmount { get; set; }

    public long Version { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ReturnRequestEntity
{
    public long ReturnId { get; set; }
    public long OrderId { get; set; }
    public OrderEntity Order { get; set; } = null!;
    public long RequestedByUserId { get; set; }
    public UserEntity RequestedBy { get; set; } = null!;
    public long? InspectedByUserId { get; set; }
    public UserEntity? InspectedBy { get; set; }

    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "PENDING"; // PENDING | INSPECTING | APPROVED | REJECTED
    public decimal? RefundAmount { get; set; }
    public string? EvidenceImagesJson { get; set; }

    public string? BankName { get; set; }
    public string? BankAccountNumber { get; set; }
    public string? BankAccountHolder { get; set; }

    public string? InspectionResult { get; set; }
    public string? RejectReason { get; set; }
    public string? RequestedItemsJson { get; set; }
    public string? RestockedItemsJson { get; set; }
    public string? AdminNote { get; set; }

    public DateTime? InspectedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class OutboxEventEntity
{
    public long Id { get; set; }
    public string AggregateType { get; set; } = string.Empty;
    public string AggregateId { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public string Topic { get; set; } = string.Empty;
    public string Payload { get; set; } = string.Empty;
    public string Status { get; set; } = "PENDING"; // PENDING | PROCESSING | PROCESSED | FAILED
    public int RetryCount { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ClaimedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
}
