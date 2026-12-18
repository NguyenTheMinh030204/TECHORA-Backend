using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Entities;
using Techora.Identity.Entities;

namespace Techora.Catalog.Data;

public interface ICatalogDbContext
{
    DbSet<UserEntity> Users { get; }
    DbSet<CategoryEntity> Categories { get; }
    DbSet<BrandEntity> Brands { get; }
    DbSet<CategoryBrandEntity> CategoryBrands { get; }
    DbSet<ProductEntity> Products { get; }
    DbSet<ProductVariantEntity> ProductVariants { get; }
    DbSet<ProductImageEntity> ProductImages { get; }
    DbSet<ProductSpecEntity> ProductSpecs { get; }
    DbSet<InventoryEntity> Inventories { get; }
    DbSet<ReviewEntity> Reviews { get; }
    DbSet<ReviewImageEntity> ReviewImages { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
