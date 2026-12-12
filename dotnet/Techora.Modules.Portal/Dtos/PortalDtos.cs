using System.ComponentModel.DataAnnotations;
using Techora.Shared.Contracts;

namespace Techora.Modules.Portal.Dtos;

// ==================== BANNER ====================
public sealed record BannerItemDto(
    long Id,
    string Title,
    string Subtitle,
    string ImageUrl,
    string TargetUrl,
    string CtaText,
    string Type);

// ==================== FAQ ====================
public sealed record FaqRequest(
    [Required(ErrorMessage = "Danh mục FAQ không được để trống")]
    string? Category,
    [Required(ErrorMessage = "Câu hỏi không được để trống")]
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

// ==================== NOTIFICATION ====================
public sealed record NotificationResponseDto(
    long NotificationId,
    long? OrderId,
    string Title,
    string Content,
    bool IsRead,
    DateTime CreatedAt);

public sealed record NotificationListResponseDto(
    List<NotificationResponseDto> Items,
    long UnreadCount,
    PageResponse<NotificationResponseDto> PageInfo);

public sealed record NotificationReadResponseDto(
    long? NotificationId,
    int UpdatedCount,
    long RemainingUnread);

// ==================== SUPPORT TICKET ====================
public sealed record SupportTicketCreateRequest(
    [Required(ErrorMessage = "Tiêu đề phiếu hỗ trợ không được để trống")]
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

// ==================== AUDIT LOG ====================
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

// ==================== REPORTS ====================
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

// ==================== REALTIME SSE ====================
public sealed record PortalRealtimeEventDto(
    string EventId,
    string Domain,
    string Action,
    string? ReferenceCode,
    string? Message,
    string Timestamp);
