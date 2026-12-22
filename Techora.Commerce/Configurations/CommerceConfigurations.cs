using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Techora.Commerce.Entities;

namespace Techora.Commerce.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<CartEntity>
{
    public void Configure(EntityTypeBuilder<CartEntity> e)
    {
        e.ToTable("carts");
        e.HasKey(x => x.CartId);
        e.Property(x => x.CartId).HasColumnName("cart_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => x.UserId).IsUnique();
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class CartItemConfiguration : IEntityTypeConfiguration<CartItemEntity>
{
    public void Configure(EntityTypeBuilder<CartItemEntity> e)
    {
        e.ToTable("cart_items");
        e.HasKey(x => x.CartItemId);
        e.Property(x => x.CartItemId).HasColumnName("cart_item_id").ValueGeneratedOnAdd();
        e.Property(x => x.CartId).HasColumnName("cart_id");
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.Quantity).HasColumnName("quantity");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => new { x.CartId, x.VariantId }).IsUnique().HasDatabaseName("uk_cart_items_cart_variant");
        e.HasOne(x => x.Cart).WithMany(c => c.Items).HasForeignKey(x => x.CartId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class WishlistConfiguration : IEntityTypeConfiguration<WishlistEntity>
{
    public void Configure(EntityTypeBuilder<WishlistEntity> e)
    {
        e.ToTable("wishlists");
        e.HasKey(x => x.WishlistId);
        e.Property(x => x.WishlistId).HasColumnName("wishlist_id").ValueGeneratedOnAdd();
        e.Property(x => x.UserId).HasColumnName("user_id");
        e.Property(x => x.ProductId).HasColumnName("product_id");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasIndex(x => new { x.UserId, x.ProductId }).IsUnique().HasDatabaseName("uk_wishlists_user_product");
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Product).WithMany().HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class InventoryTransactionConfiguration : IEntityTypeConfiguration<InventoryTransactionEntity>
{
    public void Configure(EntityTypeBuilder<InventoryTransactionEntity> e)
    {
        e.ToTable("inventory_transactions");
        e.HasKey(x => x.TxnId);
        e.Property(x => x.TxnId).HasColumnName("txn_id").ValueGeneratedOnAdd();
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.PerformedByUserId).HasColumnName("performed_by_user_id");
        e.Property(x => x.TransactionType).HasColumnName("transaction_type").HasMaxLength(32).IsRequired();
        e.Property(x => x.FormCode).HasColumnName("form_code").HasMaxLength(64);
        e.Property(x => x.Quantity).HasColumnName("quantity");
        e.Property(x => x.QtyBefore).HasColumnName("qty_before");
        e.Property(x => x.QtyAfter).HasColumnName("qty_after");
        e.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.PerformedBy).WithMany().HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.SetNull);
        e.HasIndex(x => x.VariantId).HasDatabaseName("idx_inv_txn_variant");
        e.HasIndex(x => x.OrderId).HasDatabaseName("idx_inv_txn_order");
        e.HasIndex(x => x.CreatedAt).HasDatabaseName("idx_inv_txn_created");
    }
}

public sealed class StockReservationConfiguration : IEntityTypeConfiguration<StockReservationEntity>
{
    public void Configure(EntityTypeBuilder<StockReservationEntity> e)
    {
        e.ToTable("stock_reservations");
        e.HasKey(x => x.ReservationId);
        e.Property(x => x.ReservationId).HasColumnName("reservation_id").ValueGeneratedOnAdd();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.Quantity).HasColumnName("quantity");
        e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
        e.Property(x => x.ExpiresAt).HasColumnName("expires_at");
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => new { x.OrderId, x.Status }).HasDatabaseName("idx_stock_res_order_status");
        e.HasIndex(x => new { x.Status, x.ExpiresAt }).HasDatabaseName("idx_stock_res_status_expires");
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class PromotionConfiguration : IEntityTypeConfiguration<PromotionEntity>
{
    public void Configure(EntityTypeBuilder<PromotionEntity> e)
    {
        e.ToTable("promotions");
        e.HasKey(x => x.PromotionId);
        e.Property(x => x.PromotionId).HasColumnName("promotion_id").ValueGeneratedOnAdd();
        e.Property(x => x.CreatedByUserId).HasColumnName("created_by_user_id");
        e.Property(x => x.PromotionName).HasColumnName("promotion_name").HasMaxLength(255).IsRequired();
        e.Property(x => x.Description).HasColumnName("description");
        e.Property(x => x.DiscountType).HasColumnName("discount_type").HasMaxLength(32);
        e.Property(x => x.DiscountValue).HasColumnName("discount_value").HasPrecision(18, 2);
        e.Property(x => x.StartDate).HasColumnName("start_date");
        e.Property(x => x.EndDate).HasColumnName("end_date");
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("UPCOMING");
        e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasOne(x => x.CreatedBy).WithMany().HasForeignKey(x => x.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}

public sealed class PromotionVariantConfiguration : IEntityTypeConfiguration<PromotionVariantEntity>
{
    public void Configure(EntityTypeBuilder<PromotionVariantEntity> e)
    {
        e.ToTable("promotion_variants");
        e.HasKey(x => x.PromoVariantId);
        e.Property(x => x.PromoVariantId).HasColumnName("promo_variant_id").ValueGeneratedOnAdd();
        e.Property(x => x.PromotionId).HasColumnName("promotion_id");
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.PromotionalPrice).HasColumnName("promotional_price").HasPrecision(18, 2);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.HasIndex(x => new { x.PromotionId, x.VariantId }).IsUnique().HasDatabaseName("uk_promotion_variants_promo_variant");
        e.HasOne(x => x.Promotion).WithMany(p => p.PromotionVariants).HasForeignKey(x => x.PromotionId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class VoucherConfiguration : IEntityTypeConfiguration<VoucherEntity>
{
    public void Configure(EntityTypeBuilder<VoucherEntity> e)
    {
        e.ToTable("vouchers");
        e.HasKey(x => x.VoucherId);
        e.Property(x => x.VoucherId).HasColumnName("voucher_id").ValueGeneratedOnAdd();
        e.Property(x => x.VoucherCode).HasColumnName("voucher_code").HasMaxLength(32).IsRequired();
        e.Property(x => x.VoucherName).HasColumnName("voucher_name").HasMaxLength(255).IsRequired();
        e.Property(x => x.DiscountType).HasColumnName("discount_type").HasMaxLength(32).IsRequired();
        e.Property(x => x.DiscountValue).HasColumnName("discount_value").HasPrecision(18, 2);
        e.Property(x => x.MinOrderValue).HasColumnName("min_order_value").HasPrecision(18, 2);
        e.Property(x => x.MaxDiscountAmount).HasColumnName("max_discount_amount").HasPrecision(18, 2);
        e.Property(x => x.UsageLimit).HasColumnName("usage_limit");
        e.Property(x => x.UsedCount).HasColumnName("used_count").HasDefaultValue(0);
        e.Property(x => x.StartDate).HasColumnName("start_date");
        e.Property(x => x.EndDate).HasColumnName("end_date");
        e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasIndex(x => x.VoucherCode).IsUnique().HasDatabaseName("uk_vouchers_code");
    }
}

public sealed class ProductImeiConfiguration : IEntityTypeConfiguration<ProductImeiEntity>
{
    public void Configure(EntityTypeBuilder<ProductImeiEntity> e)
    {
        e.ToTable("product_imeis");
        e.HasKey(x => x.ImeiId);
        e.Property(x => x.ImeiId).HasColumnName("imei_id").ValueGeneratedOnAdd();
        e.Property(x => x.VariantId).HasColumnName("variant_id");
        e.Property(x => x.ImeiCode).HasColumnName("imei_code").HasMaxLength(64).IsRequired();
        e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("IN_STOCK").IsRequired();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.OrderItemId).HasColumnName("order_item_id");
        e.Property(x => x.WarrantyMonths).HasColumnName("warranty_months").HasDefaultValue(12);
        e.Property(x => x.SoldAt).HasColumnName("sold_at");
        e.Property(x => x.WarrantyExpiresAt).HasColumnName("warranty_expires_at");
        e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

        e.HasIndex(x => x.ImeiCode).IsUnique().HasDatabaseName("uk_product_imeis_code");
        e.HasIndex(x => new { x.VariantId, x.Status }).HasDatabaseName("idx_product_imeis_variant_status");
        e.HasIndex(x => x.OrderId).HasDatabaseName("idx_product_imeis_order");
        e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ImeiHistoryConfiguration : IEntityTypeConfiguration<ImeiHistoryEntity>
{
    public void Configure(EntityTypeBuilder<ImeiHistoryEntity> e)
    {
        e.ToTable("imei_histories");
        e.HasKey(x => x.HistoryId);
        e.Property(x => x.HistoryId).HasColumnName("history_id").ValueGeneratedOnAdd();
        e.Property(x => x.ImeiId).HasColumnName("imei_id");
        e.Property(x => x.Action).HasColumnName("action").HasMaxLength(40).IsRequired();
        e.Property(x => x.OrderId).HasColumnName("order_id");
        e.Property(x => x.PerformedByUserId).HasColumnName("performed_by_user_id");
        e.Property(x => x.Note).HasColumnName("note").HasMaxLength(500);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");

        e.HasIndex(x => new { x.ImeiId, x.CreatedAt }).HasDatabaseName("idx_imei_histories_imei_created");
        e.HasOne(x => x.Imei).WithMany(i => i.Histories).HasForeignKey(x => x.ImeiId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.PerformedBy).WithMany().HasForeignKey(x => x.PerformedByUserId).OnDelete(DeleteBehavior.SetNull);
    }
}
