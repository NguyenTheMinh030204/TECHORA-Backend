using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;

namespace Techora.Ordering.Data;

public interface IOrderingDbContext
{
    DbSet<UserEntity> Users { get; }
    DbSet<UserAddressEntity> UserAddresses { get; }
    DbSet<AuditLogEntity> AuditLogs { get; }
    DbSet<ProductEntity> Products { get; }
    DbSet<ProductVariantEntity> ProductVariants { get; }
    DbSet<ProductImageEntity> ProductImages { get; }
    DbSet<InventoryEntity> Inventories { get; }
    DbSet<InventoryTransactionEntity> InventoryTransactions { get; }
    DbSet<CartEntity> Carts { get; }
    DbSet<CartItemEntity> CartItems { get; }
    DbSet<StockReservationEntity> StockReservations { get; }
    DbSet<PromotionEntity> Promotions { get; }
    DbSet<PromotionVariantEntity> PromotionVariants { get; }
    DbSet<VoucherEntity> Vouchers { get; }

    DbSet<OrderEntity> Orders { get; }
    DbSet<OrderItemEntity> OrderItems { get; }
    DbSet<OrderStatusHistoryEntity> OrderStatusHistories { get; }
    DbSet<PaymentEntity> Payments { get; }
    DbSet<ShipmentEntity> Shipments { get; }
    DbSet<ReturnRequestEntity> ReturnRequests { get; }
    DbSet<OutboxEventEntity> OutboxEvents { get; }

    void AddOrderNotification(long userId, long orderId, string title, string content, DateTime createdAt);
    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
