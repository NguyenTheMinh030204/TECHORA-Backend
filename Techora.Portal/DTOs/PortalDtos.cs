using System.ComponentModel.DataAnnotations;
using Techora.Shared.Contracts;

namespace Techora.Portal.DTOs;

// DTO Banner
public sealed record BannerItemDto(
    long Id,
    string Title,
    string Subtitle,
    string ImageUrl,
    string TargetUrl,
    string CtaText,
    string Type);

// DTO FAQ
public sealed record FaqRequest(
    [Required(ErrorMessage = "Danh mục FAQ không được để trống"), MaxLength(100)]
    string? Category,
    [Required(ErrorMessage = "Câu hỏi không được để trống"), MaxLength(500)]
    string? Question,
    [Required(ErrorMessage = "Câu trả lời không được để trống")]
    string? Answer,
    int SortOrder = 0,
    bool IsVisible = true);

public sealed record FaqResponseDto(
    long FaqId,
    string Category,
    string Question,
    string Answer,
    int SortOrder,
    bool IsVisible,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record FaqGroupResponseDto(
    string Category,
    List<FaqResponseDto> Items);

// DTO Thông báo
public sealed record NotificationResponseDto(
    long NotificationId,
    long? OrderId,
    string Title,
    string Content,
    bool IsRead,
    DateTime CreatedAt,
    string? OrderCode = null);

public sealed record NotificationListResponseDto(
    List<NotificationResponseDto> Items,
    long UnreadCount,
    PageResponse<NotificationResponseDto> PageInfo);

public sealed record NotificationReadResponseDto(
    long? NotificationId,
    int UpdatedCount,
    long RemainingUnread);

// DTO Phiếu hỗ trợ
public sealed record SupportTicketCreateRequest(
    [Required(ErrorMessage = "Tiêu đề phiếu hỗ trợ không được để trống"), MaxLength(255)]
    string? Subject,
    [Required(ErrorMessage = "Nội dung chi tiết không được để trống")]
    string? Description,
    string? Priority = "MEDIUM");

public sealed record SupportTicketResolveRequest(
    [Required(ErrorMessage = "Trạng thái không được để trống")]
    string? Status,
    string? Priority = null,
    string? ResolutionNote = null);

public sealed record SupportTicketResponseDto(
    long TicketId,
    long UserId,
    string CustomerName,
    string? CustomerEmail,
    string Subject,
    string Description,
    string Priority,
    string Status,
    string? ResolutionNote,
    string? HandledBy,
    DateTime? ResolvedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed class AdminSupportTicketListResponseDto : PageResponse<SupportTicketResponseDto>
{
    public Dictionary<string, long> StatusCounts { get; init; } = [];
}

// DTO Nhật ký hệ thống (Audit Log)
public sealed record AuditLogItemResponseDto(
    long LogId,
    long? UserId,
    string UserName,
    string Action,
    string EntityName,
    string? EntityId,
    string? OldValue,
    string? NewValue,
    string CreatedAt);

public sealed class AuditLogListResponseDto : PageResponse<AuditLogItemResponseDto>;

// DTO Báo cáo thống kê
public sealed record TopSellingItemResponseDto(
    int Rank,
    long ProductId,
    long VariantId,
    string Sku,
    string ProductName,
    string? Color,
    string? Rom,
    string? ImageUrl,
    decimal UnitPrice,
    long UnitsSold,
    decimal TotalRevenue,
    int RevenueShare,
    int OnHandQty,
    int AvailableQty,
    int OrderCount);

public sealed record SlowMovingItemResponseDto(
    long VariantId,
    long ProductId,
    string Sku,
    string ProductName,
    string? Color,
    string? Rom,
    int OnHandQty,
    int AvailableQty,
    long UnitsSold,
    int DaysInStock,
    decimal UnitPrice,
    decimal CapitalTiedUp,
    string Severity,
    string SuggestedAction);

public sealed record SlowMovingReportResponseDto(
    List<SlowMovingItemResponseDto> Items,
    int TotalCount,
    decimal TotalSlowCapital,
    long TotalSlowStock);

public sealed record RevenueTimelinePointDto(
    string Label,
    string Date,
    decimal Revenue,
    long OrderCount);

public sealed record RevenueCategoryBreakdownDto(
    long CategoryId,
    string CategoryName,
    decimal Revenue,
    long UnitsSold,
    double Percentage);

public sealed record RevenueBrandBreakdownDto(
    long BrandId,
    string BrandName,
    decimal Revenue,
    long UnitsSold,
    double Percentage);

public sealed record RevenueAnalyticsResponseDto(
    string Period,
    decimal AllTimeTotalRevenue,
    long AllTimeTotalOrders,
    decimal TotalRevenue,
    long TotalOrders,
    decimal AverageOrderValue,
    double MonthOverMonthGrowthPercent,
    List<RevenueTimelinePointDto> Timeline,
    List<RevenueCategoryBreakdownDto> ByCategory,
    List<RevenueBrandBreakdownDto> ByBrand);

// DTO Realtime SSE
public sealed record PortalRealtimeEventDto(
    string EventId,
    string Domain,
    string Action,
    string? ReferenceCode,
    string? Message,
    string Timestamp);

// DTO Live Chat CSKH
public sealed record ChatConversationDto(
    long ConversationId,
    long CustomerId,
    string CustomerName,
    string? CustomerEmail,
    string? CustomerPhone,
    long? AssignedStaffId,
    string? AssignedStaffName,
    string Status,
    string? LastMessagePreview,
    DateTime LastMessageAt,
    int CustomerUnreadCount,
    int StaffUnreadCount,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public sealed record ChatMessageDto(
    long MessageId,
    long ConversationId,
    long? SenderId,
    string SenderName,
    string SenderRole,
    string MessageType,
    string Content,
    string? MetadataJson,
    bool IsRead,
    DateTime CreatedAt);

public sealed record ChatMessagesPageDto(
    ChatConversationDto Conversation,
    List<ChatMessageDto> Messages,
    bool HasMore);

public sealed record ChatSendMessageRequest(
    [Required(ErrorMessage = "Nội dung tin nhắn không được để trống")]
    [MaxLength(4000, ErrorMessage = "Tin nhắn tối đa 4000 ký tự")]
    string Content,
    string MessageType = "TEXT",
    string? MetadataJson = null);

public sealed class AdminChatConversationListResponseDto : PageResponse<ChatConversationDto>
{
    public Dictionary<string, long> StatusCounts { get; init; } = [];
    public long TotalUnreadForStaff { get; init; }
}

public sealed record ChatCustomerOrderSummaryDto(
    long OrderId,
    string OrderCode,
    string Status,
    string PaymentStatus,
    decimal FinalAmount,
    DateTime CreatedAt);

public sealed record ChatCustomerContextDto(
    long UserId,
    string FullName,
    string Email,
    string? Phone,
    DateTime JoinedAt,
    List<ChatCustomerOrderSummaryDto> RecentOrders);
