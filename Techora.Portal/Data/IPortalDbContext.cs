using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using Techora.Portal.Entities;

namespace Techora.Portal.Data;

public interface IPortalDbContext
{
    DbSet<UserEntity> Users { get; }
    DbSet<AuditLogEntity> AuditLogs { get; }
    DbSet<ProductEntity> Products { get; }
    DbSet<ProductVariantEntity> ProductVariants { get; }
    DbSet<InventoryEntity> Inventories { get; }
    DbSet<OrderEntity> Orders { get; }
    DbSet<OrderItemEntity> OrderItems { get; }

    DbSet<FaqEntity> Faqs { get; }
    DbSet<NotificationEntity> Notifications { get; }
    DbSet<SupportTicketEntity> SupportTickets { get; }
    DbSet<ChatConversationEntity> ChatConversations { get; }
    DbSet<ChatMessageEntity> ChatMessages { get; }

    DatabaseFacade Database { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
