using Microsoft.EntityFrameworkCore;
using Techora.Infrastructure.Persistence.Entities;

namespace Techora.Infrastructure.Persistence;

public sealed class TechoraDbContext : DbContext
{
    public TechoraDbContext(DbContextOptions<TechoraDbContext> options) : base(options) { }

    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<UserAddressEntity> UserAddresses => Set<UserAddressEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();

    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();
    public DbSet<BrandEntity> Brands => Set<BrandEntity>();
    public DbSet<CategoryBrandEntity> CategoryBrands => Set<CategoryBrandEntity>();
    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<ProductVariantEntity> ProductVariants => Set<ProductVariantEntity>();
    public DbSet<ProductImageEntity> ProductImages => Set<ProductImageEntity>();
    public DbSet<ProductSpecEntity> ProductSpecs => Set<ProductSpecEntity>();
    public DbSet<InventoryEntity> Inventories => Set<InventoryEntity>();
    public DbSet<ReviewEntity> Reviews => Set<ReviewEntity>();
    public DbSet<ReviewImageEntity> ReviewImages => Set<ReviewImageEntity>();

    public DbSet<CartEntity> Carts => Set<CartEntity>();
    public DbSet<CartItemEntity> CartItems => Set<CartItemEntity>();
    public DbSet<WishlistEntity> Wishlists => Set<WishlistEntity>();
    public DbSet<InventoryTransactionEntity> InventoryTransactions => Set<InventoryTransactionEntity>();
    public DbSet<StockReservationEntity> StockReservations => Set<StockReservationEntity>();
    public DbSet<PromotionEntity> Promotions => Set<PromotionEntity>();
    public DbSet<PromotionVariantEntity> PromotionVariants => Set<PromotionVariantEntity>();
    public DbSet<VoucherEntity> Vouchers => Set<VoucherEntity>();

    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    public DbSet<OrderItemEntity> OrderItems => Set<OrderItemEntity>();
    public DbSet<OrderStatusHistoryEntity> OrderStatusHistories => Set<OrderStatusHistoryEntity>();
    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();
    public DbSet<ShipmentEntity> Shipments => Set<ShipmentEntity>();
    public DbSet<ReturnRequestEntity> ReturnRequests => Set<ReturnRequestEntity>();
    public DbSet<OutboxEventEntity> OutboxEvents => Set<OutboxEventEntity>();

    public DbSet<FaqEntity> Faqs => Set<FaqEntity>();
    public DbSet<NotificationEntity> Notifications => Set<NotificationEntity>();
    public DbSet<SupportTicketEntity> SupportTickets => Set<SupportTicketEntity>();
    public DbSet<ChatConversationEntity> ChatConversations => Set<ChatConversationEntity>();
    public DbSet<ChatMessageEntity> ChatMessages => Set<ChatMessageEntity>();
    public DbSet<UserSearchHistoryEntity> UserSearchHistories => Set<UserSearchHistoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserEntity>(e =>
        {
            e.ToTable("users");
            e.HasKey(x => x.UserId);
            e.Property(x => x.UserId).HasColumnName("user_id").ValueGeneratedOnAdd();
            e.Property(x => x.Role).HasColumnName("role").HasConversion<string>().HasMaxLength(32).IsRequired();
            e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30);
            e.Property(x => x.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(32).IsRequired();
            e.Property(x => x.LockReason).HasColumnName("lock_reason").HasMaxLength(500);
            e.Property(x => x.TokenVersion).HasColumnName("token_version").HasDefaultValue(0L);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            e.HasIndex(x => x.Email).IsUnique().HasDatabaseName("uk_users_email");
            e.HasIndex(x => x.Phone).IsUnique().HasDatabaseName("uk_users_phone");
        });

        modelBuilder.Entity<UserAddressEntity>(e =>
        {
            e.ToTable("user_addresses");
            e.HasKey(x => x.AddressId);
            e.Property(x => x.AddressId).HasColumnName("address_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(30).IsRequired();
            e.Property(x => x.ProvinceCode).HasColumnName("province_code").HasMaxLength(32);
            e.Property(x => x.ProvinceName).HasColumnName("province_name").HasMaxLength(120);
            e.Property(x => x.WardCode).HasColumnName("ward_code").HasMaxLength(32);
            e.Property(x => x.WardName).HasColumnName("ward_name").HasMaxLength(120);
            e.Property(x => x.StreetDetail).HasColumnName("street_detail").HasMaxLength(255);
            e.Property(x => x.AddressLine).HasColumnName("address_line").HasMaxLength(500).IsRequired();
            e.Property(x => x.IsDefault).HasColumnName("is_default").HasDefaultValue(false);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");

            e.HasOne(x => x.User)
                .WithMany(u => u.Addresses)
                .HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLogEntity>(e =>
        {
            e.ToTable("audit_logs");
            e.HasKey(x => x.LogId);
            e.Property(x => x.LogId).HasColumnName("log_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.Action).HasColumnName("action").HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityName).HasColumnName("entity_name").HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasColumnName("entity_id").HasMaxLength(100);
            e.Property(x => x.OldValue).HasColumnName("old_value");
            e.Property(x => x.NewValue).HasColumnName("new_value");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<CategoryEntity>(e =>
        {
            e.ToTable("categories");
            e.HasKey(x => x.CategoryId);
            e.Property(x => x.CategoryId).HasColumnName("category_id").ValueGeneratedOnAdd();
            e.Property(x => x.ParentId).HasColumnName("parent_id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(180).IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.IsVisible).HasColumnName("is_visible").HasDefaultValue(true);
            e.Property(x => x.VariantSchemaJson).HasColumnName("variant_schema");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BrandEntity>(e =>
        {
            e.ToTable("brands");
            e.HasKey(x => x.BrandId);
            e.Property(x => x.BrandId).HasColumnName("brand_id").ValueGeneratedOnAdd();
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
            e.Property(x => x.Slug).HasColumnName("slug").HasMaxLength(180).IsRequired();
            e.Property(x => x.LogoUrl).HasColumnName("logo_url").HasMaxLength(500);
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.IsVisible).HasColumnName("is_visible").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.Slug).IsUnique();
        });

        modelBuilder.Entity<CategoryBrandEntity>(e =>
        {
            e.ToTable("category_brands");
            e.HasKey(x => new { x.CategoryId, x.BrandId });
            e.Property(x => x.CategoryId).HasColumnName("category_id");
            e.Property(x => x.BrandId).HasColumnName("brand_id");
            e.HasOne(x => x.Category).WithMany(c => c.CategoryBrands).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Brand).WithMany(b => b.CategoryBrands).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductEntity>(e =>
        {
            e.ToTable("products");
            e.HasKey(x => x.ProductId);
            e.Property(x => x.ProductId).HasColumnName("product_id").ValueGeneratedOnAdd();
            e.Property(x => x.CategoryId).HasColumnName("category_id");
            e.Property(x => x.BrandId).HasColumnName("brand_id");
            e.Property(x => x.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            e.Property(x => x.Description).HasColumnName("description");
            e.Property(x => x.WarrantyPolicy).HasColumnName("warranty_policy").HasMaxLength(500);
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("ACTIVE");
            e.Property(x => x.SoldCount).HasColumnName("sold_count").HasDefaultValue(0);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Category).WithMany(c => c.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Brand).WithMany(b => b.Products).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ProductVariantEntity>(e =>
        {
            e.ToTable("product_variants");
            e.HasKey(x => x.VariantId);
            e.Property(x => x.VariantId).HasColumnName("variant_id").ValueGeneratedOnAdd();
            e.Property(x => x.ProductId).HasColumnName("product_id");
            e.Property(x => x.Sku).HasColumnName("sku").HasMaxLength(100).IsRequired();
            e.Property(x => x.Color).HasColumnName("color").HasMaxLength(80);
            e.Property(x => x.RamGb).HasColumnName("ram_gb");
            e.Property(x => x.RomGb).HasColumnName("rom_gb");
            e.Property(x => x.ConnectionType).HasColumnName("connection_type").HasMaxLength(80);
            e.Property(x => x.AttributesJson).HasColumnName("attributes");
            e.Property(x => x.ListPrice).HasColumnName("list_price").HasPrecision(18, 2);
            e.Property(x => x.SalePrice).HasColumnName("sale_price").HasPrecision(18, 2);
            e.Property(x => x.CompareAtPrice).HasColumnName("compare_at_price").HasPrecision(18, 2);
            e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500);
            e.Property(x => x.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.Sku).IsUnique();
            e.HasOne(x => x.Product).WithMany(p => p.Variants).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductImageEntity>(e =>
        {
            e.ToTable("product_images");
            e.HasKey(x => x.ImageId);
            e.Property(x => x.ImageId).HasColumnName("image_id").ValueGeneratedOnAdd();
            e.Property(x => x.ProductId).HasColumnName("product_id");
            e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500).IsRequired();
            e.Property(x => x.ObjectKey).HasColumnName("object_key").HasMaxLength(500);
            e.Property(x => x.IsPrimary).HasColumnName("is_primary").HasDefaultValue(false);
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Product).WithMany(p => p.Images).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ProductSpecEntity>(e =>
        {
            e.ToTable("product_specs");
            e.HasKey(x => x.SpecId);
            e.Property(x => x.SpecId).HasColumnName("spec_id").ValueGeneratedOnAdd();
            e.Property(x => x.ProductId).HasColumnName("product_id");
            e.Property(x => x.GroupName).HasColumnName("group_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.SpecName).HasColumnName("spec_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.SpecValue).HasColumnName("spec_value").HasMaxLength(500).IsRequired();
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.HasOne(x => x.Product).WithMany(p => p.Specs).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<InventoryEntity>(e =>
        {
            e.ToTable("inventories");
            e.HasKey(x => x.InventoryId);
            e.Property(x => x.InventoryId).HasColumnName("inventory_id").ValueGeneratedOnAdd();
            e.Property(x => x.VariantId).HasColumnName("variant_id");
            e.Property(x => x.OnHandQty).HasColumnName("on_hand_qty").HasDefaultValue(0);
            e.Property(x => x.ReservedQty).HasColumnName("reserved_qty").HasDefaultValue(0);
            e.Property(x => x.MinThreshold).HasColumnName("min_threshold").HasDefaultValue(5);
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.VariantId).IsUnique();
            e.HasOne(x => x.Variant).WithOne(v => v.Inventory).HasForeignKey<InventoryEntity>(x => x.VariantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReviewEntity>(e =>
        {
            e.ToTable("reviews");
            e.HasKey(x => x.ReviewId);
            e.Property(x => x.ReviewId).HasColumnName("review_id").ValueGeneratedOnAdd();
            e.Property(x => x.ProductId).HasColumnName("product_id");
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.OrderItemId).HasColumnName("order_item_id");
            e.Property(x => x.Rating).HasColumnName("rating");
            e.Property(x => x.Comment).HasColumnName("comment").IsRequired();
            e.Property(x => x.Reply).HasColumnName("reply");
            e.Property(x => x.RepliedAt).HasColumnName("replied_at");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("VISIBLE");
            e.Property(x => x.IsVerifiedPurchase).HasColumnName("is_verified_purchase").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Product).WithMany(p => p.Reviews).HasForeignKey(x => x.ProductId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReviewImageEntity>(e =>
        {
            e.ToTable("review_images");
            e.HasKey(x => x.ImageId);
            e.Property(x => x.ImageId).HasColumnName("image_id").ValueGeneratedOnAdd();
            e.Property(x => x.ReviewId).HasColumnName("review_id");
            e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500).IsRequired();
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.HasOne(x => x.Review).WithMany(r => r.Images).HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartEntity>(e =>
        {
            e.ToTable("carts");
            e.HasKey(x => x.CartId);
            e.Property(x => x.CartId).HasColumnName("cart_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.UserId).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CartItemEntity>(e =>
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
        });

        modelBuilder.Entity<WishlistEntity>(e =>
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
        });

        modelBuilder.Entity<InventoryTransactionEntity>(e =>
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
        });

        modelBuilder.Entity<StockReservationEntity>(e =>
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
        });

        modelBuilder.Entity<PromotionEntity>(e =>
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
        });

        modelBuilder.Entity<PromotionVariantEntity>(e =>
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
        });

        modelBuilder.Entity<VoucherEntity>(e =>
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
        });

        modelBuilder.Entity<OrderEntity>(e =>
        {
            e.ToTable("orders");
            e.HasKey(x => x.OrderId);
            e.Property(x => x.OrderId).HasColumnName("order_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.VoucherId).HasColumnName("voucher_id");
            e.Property(x => x.OrderCode).HasColumnName("order_code").HasMaxLength(64).IsRequired();
            e.Property(x => x.IdempotencyKey).HasColumnName("idempotency_key").HasMaxLength(128);
            e.Property(x => x.TotalAmount).HasColumnName("total_amount").HasPrecision(18, 2);
            e.Property(x => x.DiscountAmount).HasColumnName("discount_amount").HasPrecision(18, 2);
            e.Property(x => x.ShippingFee).HasColumnName("shipping_fee").HasPrecision(18, 2);
            e.Property(x => x.FinalAmount).HasColumnName("final_amount").HasPrecision(18, 2);
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(40).IsRequired();
            e.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(32).IsRequired();
            e.Property(x => x.PaymentStatus).HasColumnName("payment_status").HasMaxLength(32).IsRequired();
            e.Property(x => x.ShippingAddress).HasColumnName("shipping_address").IsRequired();
            e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150).IsRequired();
            e.Property(x => x.RecipientPhone).HasColumnName("recipient_phone").HasMaxLength(30).IsRequired();
            e.Property(x => x.Note).HasColumnName("note");
            e.Property(x => x.CancelReason).HasColumnName("cancel_reason");
            e.Property(x => x.RefundBankName).HasColumnName("refund_bank_name").HasMaxLength(100);
            e.Property(x => x.RefundAccountNumber).HasColumnName("refund_account_number").HasMaxLength(64);
            e.Property(x => x.RefundAccountHolder).HasColumnName("refund_account_holder").HasMaxLength(120);
            e.Property(x => x.RefundTransactionRef).HasColumnName("refund_transaction_ref").HasMaxLength(100);
            e.Property(x => x.RefundedAt).HasColumnName("refunded_at");
            e.Property(x => x.CompletedAt).HasColumnName("completed_at");
            e.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.OrderCode).IsUnique().HasDatabaseName("idx_orders_order_code");
            e.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("idx_orders_user_created");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Voucher).WithMany().HasForeignKey(x => x.VoucherId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<OrderItemEntity>(e =>
        {
            e.ToTable("order_items");
            e.HasKey(x => x.OrderItemId);
            e.Property(x => x.OrderItemId).HasColumnName("order_item_id").ValueGeneratedOnAdd();
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.VariantId).HasColumnName("variant_id");
            e.Property(x => x.SkuSnapshot).HasColumnName("sku_snapshot").HasMaxLength(100).IsRequired();
            e.Property(x => x.ProductNameSnapshot).HasColumnName("product_name_snapshot").HasMaxLength(255).IsRequired();
            e.Property(x => x.ColorSnapshot).HasColumnName("color_snapshot").HasMaxLength(80);
            e.Property(x => x.RomSnapshot).HasColumnName("rom_snapshot").HasMaxLength(40);
            e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500);
            e.Property(x => x.Price).HasColumnName("price").HasPrecision(18, 2);
            e.Property(x => x.Quantity).HasColumnName("quantity");
            e.Property(x => x.TotalPrice).HasColumnName("total_price").HasPrecision(18, 2);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Order).WithMany(o => o.Items).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Variant).WithMany().HasForeignKey(x => x.VariantId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<OrderStatusHistoryEntity>(e =>
        {
            e.ToTable("order_status_history");
            e.HasKey(x => x.HistoryId);
            e.Property(x => x.HistoryId).HasColumnName("history_id").ValueGeneratedOnAdd();
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.ChangedByUserId).HasColumnName("changed_by_user_id");
            e.Property(x => x.PreviousStatus).HasColumnName("previous_status").HasMaxLength(40);
            e.Property(x => x.NewStatus).HasColumnName("new_status").HasMaxLength(40).IsRequired();
            e.Property(x => x.Note).HasColumnName("note").HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Order).WithMany(o => o.StatusHistory).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.ChangedBy).WithMany().HasForeignKey(x => x.ChangedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PaymentEntity>(e =>
        {
            e.ToTable("payments");
            e.HasKey(x => x.PaymentId);
            e.Property(x => x.PaymentId).HasColumnName("payment_id").ValueGeneratedOnAdd();
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.PaymentMethod).HasColumnName("payment_method").HasMaxLength(32).IsRequired();
            e.Property(x => x.PaymentProvider).HasColumnName("payment_provider").HasMaxLength(64);
            e.Property(x => x.Amount).HasColumnName("amount").HasPrecision(18, 2);
            e.Property(x => x.TransactionRef).HasColumnName("transaction_ref").HasMaxLength(100).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
            e.Property(x => x.PaidAt).HasColumnName("paid_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.TransactionRef).IsUnique().HasDatabaseName("uk_payments_transaction_ref");
            e.HasOne(x => x.Order).WithMany(o => o.Payments).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ShipmentEntity>(e =>
        {
            e.ToTable("shipments");
            e.HasKey(x => x.ShipmentId);
            e.Property(x => x.ShipmentId).HasColumnName("shipment_id").ValueGeneratedOnAdd();
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.UpdatedByUserId).HasColumnName("updated_by_user_id");
            e.Property(x => x.TrackingNumber).HasColumnName("tracking_number").HasMaxLength(100).IsRequired();
            e.Property(x => x.CarrierName).HasColumnName("carrier_name").HasMaxLength(80).IsRequired();
            e.Property(x => x.ShippingStatus).HasColumnName("shipping_status").HasMaxLength(32).IsRequired();
            e.Property(x => x.EstimatedDelivery).HasColumnName("estimated_delivery");
            e.Property(x => x.ShippedAt).HasColumnName("shipped_at");
            e.Property(x => x.DeliveredAt).HasColumnName("delivered_at");
            e.Property(x => x.FailReason).HasColumnName("fail_reason").HasMaxLength(500);
            e.Property(x => x.Notes).HasColumnName("notes").HasMaxLength(500);
            e.Property(x => x.RecipientName).HasColumnName("recipient_name").HasMaxLength(150);
            e.Property(x => x.RecipientPhone).HasColumnName("recipient_phone").HasMaxLength(30);
            e.Property(x => x.ShippingAddress).HasColumnName("shipping_address");
            e.Property(x => x.CodAmount).HasColumnName("cod_amount").HasPrecision(18, 2);
            e.Property(x => x.Version).HasColumnName("version").IsConcurrencyToken();
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasIndex(x => x.TrackingNumber).IsUnique();
            e.HasOne(x => x.Order).WithMany(o => o.Shipments).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.UpdatedBy).WithMany().HasForeignKey(x => x.UpdatedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ReturnRequestEntity>(e =>
        {
            e.ToTable("return_requests");
            e.HasKey(x => x.ReturnId);
            e.Property(x => x.ReturnId).HasColumnName("return_id").ValueGeneratedOnAdd();
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.RequestedByUserId).HasColumnName("requested_by_user_id");
            e.Property(x => x.InspectedByUserId).HasColumnName("inspected_by_user_id");
            e.Property(x => x.Reason).HasColumnName("reason").HasMaxLength(500).IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
            e.Property(x => x.RefundAmount).HasColumnName("refund_amount").HasPrecision(18, 2);
            e.Property(x => x.EvidenceImagesJson).HasColumnName("evidence_images");
            e.Property(x => x.BankName).HasColumnName("bank_name").HasMaxLength(100);
            e.Property(x => x.BankAccountNumber).HasColumnName("bank_account_number").HasMaxLength(64);
            e.Property(x => x.BankAccountHolder).HasColumnName("bank_account_holder").HasMaxLength(120);
            e.Property(x => x.InspectionResult).HasColumnName("inspection_result").HasMaxLength(500);
            e.Property(x => x.RejectReason).HasColumnName("reject_reason").HasMaxLength(500);
            e.Property(x => x.RequestedItemsJson).HasColumnName("requested_items");
            e.Property(x => x.RestockedItemsJson).HasColumnName("restocked_items");
            e.Property(x => x.AdminNote).HasColumnName("admin_note").HasMaxLength(500);
            e.Property(x => x.InspectedAt).HasColumnName("inspected_at");
            e.Property(x => x.ApprovedAt).HasColumnName("approved_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Order).WithMany(o => o.ReturnRequests).HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.RequestedBy).WithMany().HasForeignKey(x => x.RequestedByUserId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.InspectedBy).WithMany().HasForeignKey(x => x.InspectedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<OutboxEventEntity>(e =>
        {
            e.ToTable("outbox_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").ValueGeneratedOnAdd();
            e.Property(x => x.AggregateType).HasColumnName("aggregate_type").HasMaxLength(100).IsRequired();
            e.Property(x => x.AggregateId).HasColumnName("aggregate_id").HasMaxLength(100).IsRequired();
            e.Property(x => x.EventType).HasColumnName("event_type").HasMaxLength(100).IsRequired();
            e.Property(x => x.Topic).HasColumnName("topic").HasMaxLength(150).IsRequired();
            e.Property(x => x.Payload).HasColumnName("payload").IsRequired();
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).IsRequired();
            e.Property(x => x.RetryCount).HasColumnName("retry_count").HasDefaultValue(0);
            e.Property(x => x.LastError).HasColumnName("last_error").HasMaxLength(500);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.ClaimedAt).HasColumnName("claimed_at");
            e.Property(x => x.ProcessedAt).HasColumnName("processed_at");
            e.HasIndex(x => new { x.Status, x.CreatedAt }).HasDatabaseName("idx_outbox_status_created");
        });

        modelBuilder.Entity<FaqEntity>(e =>
        {
            e.ToTable("faqs");
            e.HasKey(x => x.FaqId);
            e.Property(x => x.FaqId).HasColumnName("faq_id").ValueGeneratedOnAdd();
            e.Property(x => x.Category).HasColumnName("category").HasMaxLength(100).IsRequired();
            e.Property(x => x.Question).HasColumnName("question").HasMaxLength(500).IsRequired();
            e.Property(x => x.Answer).HasColumnName("answer").IsRequired();
            e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            e.Property(x => x.IsVisible).HasColumnName("is_visible").HasDefaultValue(true);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<NotificationEntity>(e =>
        {
            e.ToTable("notifications");
            e.HasKey(x => x.NotificationId);
            e.Property(x => x.NotificationId).HasColumnName("notification_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.OrderId).HasColumnName("order_id");
            e.Property(x => x.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
            e.Property(x => x.Content).HasColumnName("content").IsRequired();
            e.Property(x => x.IsRead).HasColumnName("is_read").HasDefaultValue(false);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Order).WithMany().HasForeignKey(x => x.OrderId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SupportTicketEntity>(e =>
        {
            e.ToTable("support_tickets");
            e.HasKey(x => x.TicketId);
            e.Property(x => x.TicketId).HasColumnName("ticket_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.HandledByUserId).HasColumnName("handled_by_user_id");
            e.Property(x => x.Subject).HasColumnName("subject").HasMaxLength(255).IsRequired();
            e.Property(x => x.Description).HasColumnName("description").IsRequired();
            e.Property(x => x.Priority).HasColumnName("priority").HasMaxLength(32).HasDefaultValue("MEDIUM");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("OPEN");
            e.Property(x => x.ResolutionNote).HasColumnName("resolution_note");
            e.Property(x => x.ResolvedAt).HasColumnName("resolved_at");
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.HandledBy).WithMany().HasForeignKey(x => x.HandledByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<ChatConversationEntity>(e =>
        {
            e.ToTable("chat_conversations");
            e.HasKey(x => x.ConversationId);
            e.Property(x => x.ConversationId).HasColumnName("conversation_id").ValueGeneratedOnAdd();
            e.Property(x => x.CustomerId).HasColumnName("customer_id");
            e.Property(x => x.AssignedStaffId).HasColumnName("assigned_staff_id");
            e.Property(x => x.Status).HasColumnName("status").HasMaxLength(32).HasDefaultValue("OPEN").IsRequired();
            e.Property(x => x.LastMessagePreview).HasColumnName("last_message_preview").HasMaxLength(500);
            e.Property(x => x.LastMessageAt).HasColumnName("last_message_at");
            e.Property(x => x.CustomerUnreadCount).HasColumnName("customer_unread_count").HasDefaultValue(0);
            e.Property(x => x.StaffUnreadCount).HasColumnName("staff_unread_count").HasDefaultValue(0);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
            e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.AssignedStaff).WithMany().HasForeignKey(x => x.AssignedStaffId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CustomerId).HasDatabaseName("idx_chat_conv_customer");
            e.HasIndex(x => new { x.Status, x.LastMessageAt }).HasDatabaseName("idx_chat_conv_status_last");
        });

        modelBuilder.Entity<ChatMessageEntity>(e =>
        {
            e.ToTable("chat_messages");
            e.HasKey(x => x.MessageId);
            e.Property(x => x.MessageId).HasColumnName("message_id").ValueGeneratedOnAdd();
            e.Property(x => x.ConversationId).HasColumnName("conversation_id");
            e.Property(x => x.SenderId).HasColumnName("sender_id");
            e.Property(x => x.SenderRole).HasColumnName("sender_role").HasMaxLength(32).IsRequired();
            e.Property(x => x.MessageType).HasColumnName("message_type").HasMaxLength(32).HasDefaultValue("TEXT").IsRequired();
            e.Property(x => x.Content).HasColumnName("content").IsRequired();
            e.Property(x => x.MetadataJson).HasColumnName("metadata_json");
            e.Property(x => x.IsRead).HasColumnName("is_read").HasDefaultValue(false);
            e.Property(x => x.CreatedAt).HasColumnName("created_at");
            e.HasOne(x => x.Conversation).WithMany(c => c.Messages).HasForeignKey(x => x.ConversationId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Sender).WithMany().HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.ConversationId, x.CreatedAt }).HasDatabaseName("idx_chat_msg_conv_created");
        });

        modelBuilder.Entity<UserSearchHistoryEntity>(e =>
        {
            e.ToTable("user_search_histories");
            e.HasKey(x => x.SearchHistoryId);
            e.Property(x => x.SearchHistoryId).HasColumnName("search_history_id").ValueGeneratedOnAdd();
            e.Property(x => x.UserId).HasColumnName("user_id");
            e.Property(x => x.Keyword).HasColumnName("keyword").HasMaxLength(120).IsRequired();
            e.Property(x => x.NormalizedKeyword).HasColumnName("normalized_keyword").HasMaxLength(120).IsRequired();
            e.Property(x => x.SearchedAt).HasColumnName("searched_at");
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.UserId, x.NormalizedKeyword }).IsUnique().HasDatabaseName("uk_user_search_history_kw");
            e.HasIndex(x => new { x.UserId, x.SearchedAt }).HasDatabaseName("idx_user_search_history_recent");
        });
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is UserEntity u)
            {
                if (entry.State == EntityState.Added) u.CreatedAt = now;
                if (entry.State is EntityState.Added or EntityState.Modified) u.UpdatedAt = now;
            }
            else if (entry.Entity is UserAddressEntity a)
            {
                if (entry.State == EntityState.Added) a.CreatedAt = now;
                if (entry.State is EntityState.Added or EntityState.Modified) a.UpdatedAt = now;
            }
            else if (entry.Entity is AuditLogEntity l && entry.State == EntityState.Added)
            {
                l.CreatedAt = now;
            }
        }
        return base.SaveChangesAsync(cancellationToken);
    }
}
