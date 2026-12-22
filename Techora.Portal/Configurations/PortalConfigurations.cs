using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Techora.Portal.Entities;

namespace Techora.Portal.Configurations;

public sealed class FaqConfiguration : IEntityTypeConfiguration<FaqEntity>
{
    public void Configure(EntityTypeBuilder<FaqEntity> e)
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
        e.HasIndex(x => new { x.IsVisible, x.Category, x.SortOrder }).HasDatabaseName("idx_faqs_visible_cat_sort");
    }
}

public sealed class NotificationConfiguration : IEntityTypeConfiguration<NotificationEntity>
{
    public void Configure(EntityTypeBuilder<NotificationEntity> e)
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
        e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt }).HasDatabaseName("idx_notifications_user_read_created");
    }
}

public sealed class SupportTicketConfiguration : IEntityTypeConfiguration<SupportTicketEntity>
{
    public void Configure(EntityTypeBuilder<SupportTicketEntity> e)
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
        e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.HandledBy).WithMany().HasForeignKey(x => x.HandledByUserId).OnDelete(DeleteBehavior.SetNull);
        e.HasIndex(x => new { x.UserId, x.CreatedAt }).HasDatabaseName("idx_tickets_user_created");
    }
}

public sealed class ChatConversationConfiguration : IEntityTypeConfiguration<ChatConversationEntity>
{
    public void Configure(EntityTypeBuilder<ChatConversationEntity> e)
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
        e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.AssignedStaff).WithMany().HasForeignKey(x => x.AssignedStaffId).OnDelete(DeleteBehavior.SetNull);
        e.HasIndex(x => x.CustomerId).IsUnique().HasDatabaseName("uk_chat_conv_customer");
        e.HasIndex(x => new { x.Status, x.LastMessageAt }).HasDatabaseName("idx_chat_conv_status_last");
    }
}

public sealed class ChatMessageConfiguration : IEntityTypeConfiguration<ChatMessageEntity>
{
    public void Configure(EntityTypeBuilder<ChatMessageEntity> e)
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
    }
}
