using Techora.Identity.Entities;
using Techora.Ordering.Entities;

namespace Techora.Portal.Entities;

public sealed class FaqEntity
{
    public long FaqId { get; set; }
    public string Category { get; set; } = "GENERAL";
    public string Question { get; set; } = string.Empty;
    public string Answer { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class NotificationEntity
{
    public long NotificationId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public long? OrderId { get; set; }
    public OrderEntity? Order { get; set; }

    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class SupportTicketEntity
{
    public long TicketId { get; set; }
    public long UserId { get; set; }
    public UserEntity User { get; set; } = null!;
    public long? HandledByUserId { get; set; }
    public UserEntity? HandledBy { get; set; }

    public string Subject { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Priority { get; set; } = "MEDIUM"; // LOW | MEDIUM | HIGH | URGENT
    public string Status { get; set; } = "OPEN"; // OPEN | IN_PROGRESS | RESOLVED | CLOSED
    public string? ResolutionNote { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public sealed class ChatConversationEntity
{
    public long ConversationId { get; set; }
    public long CustomerId { get; set; }
    public UserEntity Customer { get; set; } = null!;
    public long? AssignedStaffId { get; set; }
    public UserEntity? AssignedStaff { get; set; }

    public string Status { get; set; } = "OPEN"; // OPEN | ASSIGNED | CLOSED
    public string? LastMessagePreview { get; set; }
    public DateTime LastMessageAt { get; set; } = DateTime.UtcNow;
    public int CustomerUnreadCount { get; set; }
    public int StaffUnreadCount { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<ChatMessageEntity> Messages { get; set; } = new List<ChatMessageEntity>();
}

public sealed class ChatMessageEntity
{
    public long MessageId { get; set; }
    public long ConversationId { get; set; }
    public ChatConversationEntity Conversation { get; set; } = null!;
    public long? SenderId { get; set; }
    public UserEntity? Sender { get; set; }

    public string SenderRole { get; set; } = "CUSTOMER"; // CUSTOMER | STAFF | ADMIN | SYSTEM
    public string MessageType { get; set; } = "TEXT"; // TEXT | IMAGE | PRODUCT_CARD | ORDER_CARD
    public string Content { get; set; } = string.Empty;
    public string? MetadataJson { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
