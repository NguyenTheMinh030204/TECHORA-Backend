using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Techora.Catalog.Entities;

namespace Techora.Catalog.Configurations;

public sealed class CategoryConfiguration : IEntityTypeConfiguration<CategoryEntity>
{
    public void Configure(EntityTypeBuilder<CategoryEntity> e)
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
    }
}

public sealed class BrandConfiguration : IEntityTypeConfiguration<BrandEntity>
{
    public void Configure(EntityTypeBuilder<BrandEntity> e)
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
    }
}

public sealed class CategoryBrandConfiguration : IEntityTypeConfiguration<CategoryBrandEntity>
{
    public void Configure(EntityTypeBuilder<CategoryBrandEntity> e)
    {
        e.ToTable("category_brands");
        e.HasKey(x => new { x.CategoryId, x.BrandId });
        e.Property(x => x.CategoryId).HasColumnName("category_id");
        e.Property(x => x.BrandId).HasColumnName("brand_id");
        e.HasOne(x => x.Category).WithMany(c => c.CategoryBrands).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Brand).WithMany(b => b.CategoryBrands).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class ProductConfiguration : IEntityTypeConfiguration<ProductEntity>
{
    public void Configure(EntityTypeBuilder<ProductEntity> e)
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
        e.Property(x => x.TrackImei).HasColumnName("track_imei").HasDefaultValue(false);
        e.Property(x => x.CreatedAt).HasColumnName("created_at");
        e.Property(x => x.UpdatedAt).HasColumnName("updated_at");
        e.HasOne(x => x.Category).WithMany(c => c.Products).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.Brand).WithMany(b => b.Products).HasForeignKey(x => x.BrandId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.Status, x.CategoryId, x.BrandId }).HasDatabaseName("idx_products_status_cat_brand");
    }
}

public sealed class ProductVariantConfiguration : IEntityTypeConfiguration<ProductVariantEntity>
{
    public void Configure(EntityTypeBuilder<ProductVariantEntity> e)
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
    }
}

public sealed class ProductImageConfiguration : IEntityTypeConfiguration<ProductImageEntity>
{
    public void Configure(EntityTypeBuilder<ProductImageEntity> e)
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
    }
}

public sealed class ProductSpecConfiguration : IEntityTypeConfiguration<ProductSpecEntity>
{
    public void Configure(EntityTypeBuilder<ProductSpecEntity> e)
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
    }
}

public sealed class InventoryConfiguration : IEntityTypeConfiguration<InventoryEntity>
{
    public void Configure(EntityTypeBuilder<InventoryEntity> e)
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
    }
}

public sealed class ReviewConfiguration : IEntityTypeConfiguration<ReviewEntity>
{
    public void Configure(EntityTypeBuilder<ReviewEntity> e)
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
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.ProductId, x.Status, x.CreatedAt }).HasDatabaseName("idx_reviews_prod_status_created");
        e.HasIndex(x => new { x.UserId, x.OrderItemId }).HasDatabaseName("idx_reviews_user_order_item");
    }
}

public sealed class ReviewImageConfiguration : IEntityTypeConfiguration<ReviewImageEntity>
{
    public void Configure(EntityTypeBuilder<ReviewImageEntity> e)
    {
        e.ToTable("review_images");
        e.HasKey(x => x.ImageId);
        e.Property(x => x.ImageId).HasColumnName("image_id").ValueGeneratedOnAdd();
        e.Property(x => x.ReviewId).HasColumnName("review_id");
        e.Property(x => x.ImageUrl).HasColumnName("image_url").HasMaxLength(500).IsRequired();
        e.Property(x => x.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
        e.HasOne(x => x.Review).WithMany(r => r.Images).HasForeignKey(x => x.ReviewId).OnDelete(DeleteBehavior.Cascade);
    }
}
