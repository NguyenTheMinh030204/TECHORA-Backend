using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;

namespace Techora.Commerce.Data;

public interface ICommerceDbContext
{
    DatabaseFacade Database { get; }

    DbSet<UserEntity> Users { get; }
    DbSet<AuditLogEntity> AuditLogs { get; }
    DbSet<CategoryEntity> Categories { get; }
    DbSet<ProductEntity> Products { get; }
    DbSet<ProductVariantEntity> ProductVariants { get; }
    DbSet<ProductImageEntity> ProductImages { get; }
    DbSet<ProductSpecEntity> ProductSpecs { get; }
    DbSet<InventoryEntity> Inventories { get; }

    DbSet<CartEntity> Carts { get; }
    DbSet<CartItemEntity> CartItems { get; }
    DbSet<WishlistEntity> Wishlists { get; }
    DbSet<InventoryTransactionEntity> InventoryTransactions { get; }
    DbSet<ProductImeiEntity> ProductImeis { get; }
    DbSet<ImeiHistoryEntity> ImeiHistories { get; }
    DbSet<StockReservationEntity> StockReservations { get; }
    DbSet<PromotionEntity> Promotions { get; }
    DbSet<PromotionVariantEntity> PromotionVariants { get; }
    DbSet<VoucherEntity> Vouchers { get; }

    EntityEntry<TEntity> Entry<TEntity>(TEntity entity) where TEntity : class;
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
