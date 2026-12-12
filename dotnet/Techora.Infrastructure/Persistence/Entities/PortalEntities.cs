namespace Techora.Infrastructure.Persistence.Entities;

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
