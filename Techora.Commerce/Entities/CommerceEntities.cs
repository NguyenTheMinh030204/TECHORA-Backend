using Techora.Identity.Entities;
using Techora.Catalog.Entities;

namespace Techora.Commerce.Entities;

public sealed class CartEntity
{
    public long CartId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CartItemEntity> Items { get; set; } = new List<CartItemEntity>();
}

public sealed class CartItemEntity
{
    public long CartItemId { get; set; }
    public long CartId { get; set; }
    public CartEntity Cart { get; set; } = null!;
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;
    public int Quantity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class WishlistEntity
{
    public long WishlistId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public long ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class InventoryTransactionEntity
{
    public long TxnId { get; set; }
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;
    public long? OrderId { get; set; }
    public long? PerformedByUserId { get; set; }
    public UserEntity? PerformedBy { get; set; }

    public string TransactionType { get; set; } = "ADJUST"; // IMPORT | EXPORT | ADJUST | RETURN
    public string? FormCode { get; set; }
    public int Quantity { get; set; }
    public int QtyBefore { get; set; }
    public int QtyAfter { get; set; }
    public string? Reason { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public enum ReservationStatus
{
    RESERVED,
    CONFIRMED,
    RELEASED,
    EXPIRED
}

public sealed class StockReservationEntity
{
    public long ReservationId { get; set; }
    public long OrderId { get; set; }
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;
    public int Quantity { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.RESERVED;
    public DateTime? ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class PromotionEntity
{
    public long PromotionId { get; set; }
    public long? CreatedByUserId { get; set; }
    public UserEntity? CreatedBy { get; set; }

    public string PromotionName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? DiscountType { get; set; }
    public decimal? DiscountValue { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "UPCOMING"; // UPCOMING | ACTIVE | PAUSED | ENDED
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<PromotionVariantEntity> PromotionVariants { get; set; } = new List<PromotionVariantEntity>();

    public string ResolveStatus(DateTime utcNow)
    {
        var manuallyPaused = string.Equals(Status, "PAUSED", StringComparison.OrdinalIgnoreCase)
            || (!IsActive && !string.Equals(Status, "ENDED", StringComparison.OrdinalIgnoreCase));
        if (manuallyPaused) return "PAUSED";

        if (string.Equals(Status, "ENDED", StringComparison.OrdinalIgnoreCase)
            || (EndDate.HasValue && utcNow > EndDate.Value))
        {
            return "ENDED";
        }

        if (StartDate.HasValue && utcNow < StartDate.Value)
        {
            return "UPCOMING";
        }

        return "ACTIVE";
    }
}

public sealed class PromotionVariantEntity
{
    public long PromoVariantId { get; set; }
    public long PromotionId { get; set; }
    public PromotionEntity Promotion { get; set; } = null!;
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;
    public decimal PromotionalPrice { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class VoucherEntity
{
    public long VoucherId { get; set; }
    public string VoucherCode { get; set; } = string.Empty;
    public string VoucherName { get; set; } = string.Empty;
    public string DiscountType { get; set; } = "FIXED"; // FIXED | PERCENT
    public decimal DiscountValue { get; set; }
    public decimal? MinOrderValue { get; set; }
    public decimal? MaxDiscountAmount { get; set; }
    public int? UsageLimit { get; set; }
    public int UsedCount { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ProductImeiEntity
{
    public long ImeiId { get; set; }
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;
    public string ImeiCode { get; set; } = string.Empty;
    public string Status { get; set; } = "IN_STOCK"; // IN_STOCK | SOLD | DEFECTIVE
    public long? OrderId { get; set; }
    public long? OrderItemId { get; set; }
    public int WarrantyMonths { get; set; } = 12;
    public DateTime? SoldAt { get; set; }
    public DateTime? WarrantyExpiresAt { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ImeiHistoryEntity> Histories { get; set; } = new List<ImeiHistoryEntity>();
}

public sealed class ImeiHistoryEntity
{
    public long HistoryId { get; set; }
    public long ImeiId { get; set; }
    public ProductImeiEntity Imei { get; set; } = null!;
    public string Action { get; set; } = string.Empty; // IMPORT | SOLD | WARRANTY_ACTIVE | RETURN_RESTOCK | RETURN_DEFECTIVE | STATUS_UPDATE
    public long? OrderId { get; set; }
    public long? PerformedByUserId { get; set; }
    public UserEntity? PerformedBy { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
