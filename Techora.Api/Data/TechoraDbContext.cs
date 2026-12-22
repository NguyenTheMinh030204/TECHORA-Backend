using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Data;
using Techora.Catalog.Entities;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Identity.Data;
using Techora.Identity.Entities;
using Techora.Ordering.Data;
using Techora.Ordering.Entities;
using Techora.Portal.Data;
using Techora.Portal.Entities;

namespace Techora.Api.Data;

public sealed class TechoraDbContext(DbContextOptions<TechoraDbContext> options)
    : DbContext(options),
      IIdentityDbContext,
      ICatalogDbContext,
      ICommerceDbContext,
      IOrderingDbContext,
      IPortalDbContext
{
    // Module Identity
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<UserAddressEntity> UserAddresses => Set<UserAddressEntity>();
    public DbSet<AuditLogEntity> AuditLogs => Set<AuditLogEntity>();
    public DbSet<UserSearchHistoryEntity> UserSearchHistories => Set<UserSearchHistoryEntity>();

    // Module Catalog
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

    // Module Commerce
    public DbSet<CartEntity> Carts => Set<CartEntity>();
    public DbSet<CartItemEntity> CartItems => Set<CartItemEntity>();
    public DbSet<WishlistEntity> Wishlists => Set<WishlistEntity>();
    public DbSet<InventoryTransactionEntity> InventoryTransactions => Set<InventoryTransactionEntity>();
    public DbSet<ProductImeiEntity> ProductImeis => Set<ProductImeiEntity>();
    public DbSet<ImeiHistoryEntity> ImeiHistories => Set<ImeiHistoryEntity>();
    public DbSet<StockReservationEntity> StockReservations => Set<StockReservationEntity>();
    public DbSet<PromotionEntity> Promotions => Set<PromotionEntity>();
    public DbSet<PromotionVariantEntity> PromotionVariants => Set<PromotionVariantEntity>();
    public DbSet<VoucherEntity> Vouchers => Set<VoucherEntity>();

    // Module Ordering
    public DbSet<OrderEntity> Orders => Set<OrderEntity>();
    public DbSet<OrderItemEntity> OrderItems => Set<OrderItemEntity>();
    public DbSet<OrderStatusHistoryEntity> OrderStatusHistories => Set<OrderStatusHistoryEntity>();
    public DbSet<PaymentEntity> Payments => Set<PaymentEntity>();
    public DbSet<ShipmentEntity> Shipments => Set<ShipmentEntity>();
    public DbSet<ReturnRequestEntity> ReturnRequests => Set<ReturnRequestEntity>();
    public DbSet<OutboxEventEntity> OutboxEvents => Set<OutboxEventEntity>();

    // Module Portal
    public DbSet<FaqEntity> Faqs => Set<FaqEntity>();
    public DbSet<NotificationEntity> Notifications => Set<NotificationEntity>();
    public DbSet<SupportTicketEntity> SupportTickets => Set<SupportTicketEntity>();
    public DbSet<ChatConversationEntity> ChatConversations => Set<ChatConversationEntity>();
    public DbSet<ChatMessageEntity> ChatMessages => Set<ChatMessageEntity>();

    public void AddOrderNotification(long userId, long orderId, string title, string content, DateTime createdAt)
    {
        Notifications.Add(new NotificationEntity
        {
            UserId = userId,
            OrderId = orderId,
            Title = title,
            Content = content,
            IsRead = false,
            CreatedAt = createdAt
        });
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(UserEntity).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProductEntity).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(CartEntity).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrderEntity).Assembly);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationEntity).Assembly);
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
