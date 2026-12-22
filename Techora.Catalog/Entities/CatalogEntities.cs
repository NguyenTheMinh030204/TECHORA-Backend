using Techora.Identity.Entities;

namespace Techora.Catalog.Entities;

public sealed class CategoryEntity
{
    public long CategoryId { get; set; }
    public long? ParentId { get; set; }
    public CategoryEntity? Parent { get; set; }
    public ICollection<CategoryEntity> Children { get; set; } = new List<CategoryEntity>();

    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? Description { get; set; }
    public bool IsVisible { get; set; } = true;
    public string? VariantSchemaJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CategoryBrandEntity> CategoryBrands { get; set; } = new List<CategoryBrandEntity>();
    public ICollection<ProductEntity> Products { get; set; } = new List<ProductEntity>();
}

public sealed class BrandEntity
{
    public long BrandId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public string? LogoUrl { get; set; }
    public string? Description { get; set; }
    public bool IsVisible { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<CategoryBrandEntity> CategoryBrands { get; set; } = new List<CategoryBrandEntity>();
    public ICollection<ProductEntity> Products { get; set; } = new List<ProductEntity>();
}

public sealed class CategoryBrandEntity
{
    public long CategoryId { get; set; }
    public CategoryEntity Category { get; set; } = null!;
    public long BrandId { get; set; }
    public BrandEntity Brand { get; set; } = null!;
}

public sealed class ProductEntity
{
    public long ProductId { get; set; }
    public long CategoryId { get; set; }
    public CategoryEntity Category { get; set; } = null!;
    public long BrandId { get; set; }
    public BrandEntity Brand { get; set; } = null!;

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? WarrantyPolicy { get; set; }
    public string Status { get; set; } = "ACTIVE";
    public int SoldCount { get; set; } = 0;
    public bool TrackImei { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ProductVariantEntity> Variants { get; set; } = new List<ProductVariantEntity>();
    public ICollection<ProductImageEntity> Images { get; set; } = new List<ProductImageEntity>();
    public ICollection<ProductSpecEntity> Specs { get; set; } = new List<ProductSpecEntity>();
    public ICollection<ReviewEntity> Reviews { get; set; } = new List<ReviewEntity>();
}

public sealed class ProductVariantEntity
{
    public long VariantId { get; set; }
    public long ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    public string Sku { get; set; } = string.Empty;
    public string? Color { get; set; }
    public int? RamGb { get; set; }
    public int? RomGb { get; set; }
    public string? ConnectionType { get; set; }
    public string? AttributesJson { get; set; }
    public decimal ListPrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal? CompareAtPrice { get; set; }
    public string? ImageUrl { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public InventoryEntity? Inventory { get; set; }
}

public sealed class ProductImageEntity
{
    public long ImageId { get; set; }
    public long ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    public string ImageUrl { get; set; } = string.Empty;
    public string? ObjectKey { get; set; }
    public bool IsPrimary { get; set; }
    public int SortOrder { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ProductSpecEntity
{
    public long SpecId { get; set; }
    public long ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;

    public string GroupName { get; set; } = string.Empty;
    public string SpecName { get; set; } = string.Empty;
    public string SpecValue { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

public sealed class InventoryEntity
{
    public long InventoryId { get; set; }
    public long VariantId { get; set; }
    public ProductVariantEntity Variant { get; set; } = null!;

    public int OnHandQty { get; set; }
    public int ReservedQty { get; set; }
    public int MinThreshold { get; set; } = 5;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public int AvailableQty => Math.Max(0, OnHandQty - ReservedQty);
}

public sealed class ReviewEntity
{
    public long ReviewId { get; set; }
    public long ProductId { get; set; }
    public ProductEntity Product { get; set; } = null!;
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public long? OrderItemId { get; set; }

    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public string? Reply { get; set; }
    public DateTime? RepliedAt { get; set; }
    public string Status { get; set; } = "VISIBLE"; // VISIBLE | HIDDEN
    public bool IsVerifiedPurchase { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ReviewImageEntity> Images { get; set; } = new List<ReviewImageEntity>();
}

public sealed class ReviewImageEntity
{
    public long ImageId { get; set; }
    public long ReviewId { get; set; }
    public ReviewEntity Review { get; set; } = null!;
    public string ImageUrl { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}
