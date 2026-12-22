using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using Microsoft.EntityFrameworkCore;
using Techora.Portal.Data;
using Techora.Portal.Entities;
using Techora.Portal.DTOs;
using Techora.Shared.Caching;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Portal.Services;

public interface IFaqService
{
    Task<List<FaqGroupResponseDto>> GetPublicFaqGroupsAsync(string? category, CancellationToken ct);
    Task<List<FaqResponseDto>> GetAdminFaqsAsync(CancellationToken ct);
    Task<FaqResponseDto> CreateFaqAsync(FaqRequest request, CancellationToken ct);
    Task<FaqResponseDto> UpdateFaqAsync(long id, FaqRequest request, CancellationToken ct);
    Task DeleteFaqAsync(long id, CancellationToken ct);
}

public sealed class FaqService : IFaqService
{
    private const string PublicFaqCacheKey = "techora:portal:faqs:public";
    private readonly IPortalDbContext _db;
    private readonly ICacheStore _cache;

    public FaqService(IPortalDbContext db, ICacheStore cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<List<FaqGroupResponseDto>> GetPublicFaqGroupsAsync(string? category, CancellationToken ct)
    {
        var allGroups = await _cache.GetAsync<List<FaqGroupResponseDto>>(PublicFaqCacheKey, ct);
        if (allGroups is null)
        {
            var rows = await _db.Faqs.AsNoTracking()
                .Where(f => f.IsVisible)
                .OrderBy(f => f.Category)
                .ThenBy(f => f.SortOrder)
                .ThenBy(f => f.FaqId)
                .ToListAsync(ct);

            allGroups = rows
                .GroupBy(f => f.Category)
                .Select(g => new FaqGroupResponseDto(g.Key, g.Select(MapFaq).ToList()))
                .ToList();

            await _cache.SetAsync(PublicFaqCacheKey, allGroups, TimeSpan.FromMinutes(5), ct);
        }

        if (string.IsNullOrWhiteSpace(category))
        {
            return allGroups;
        }

        var cat = category.Trim();
        return allGroups
            .Where(g => string.Equals(g.Category, cat, StringComparison.OrdinalIgnoreCase))
            .ToList();
    }

    public async Task<List<FaqResponseDto>> GetAdminFaqsAsync(CancellationToken ct) =>
        (await _db.Faqs.AsNoTracking()
            .OrderBy(f => f.Category)
            .ThenBy(f => f.SortOrder)
            .ThenByDescending(f => f.FaqId)
            .ToListAsync(ct))
        .Select(MapFaq)
        .ToList();

    public async Task<FaqResponseDto> CreateFaqAsync(FaqRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var entity = new FaqEntity
        {
            Category = request.Category!.Trim(),
            Question = request.Question!.Trim(),
            Answer = request.Answer!.Trim(),
            SortOrder = request.SortOrder,
            IsVisible = request.IsVisible,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.Faqs.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _cache.RemoveAsync(PublicFaqCacheKey, ct);
        return MapFaq(entity);
    }

    public async Task<FaqResponseDto> UpdateFaqAsync(long id, FaqRequest request, CancellationToken ct)
    {
        var entity = await _db.Faqs.FirstOrDefaultAsync(f => f.FaqId == id, ct)
            ?? throw AppException.NotFound($"Không tìm thấy FAQ ID {id}.", "ERR_FAQ_NOT_FOUND");

        entity.Category = request.Category!.Trim();
        entity.Question = request.Question!.Trim();
        entity.Answer = request.Answer!.Trim();
        entity.SortOrder = request.SortOrder;
        entity.IsVisible = request.IsVisible;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await _cache.RemoveAsync(PublicFaqCacheKey, ct);
        return MapFaq(entity);
    }

    public async Task DeleteFaqAsync(long id, CancellationToken ct)
    {
        var entity = await _db.Faqs.FirstOrDefaultAsync(f => f.FaqId == id, ct)
            ?? throw AppException.NotFound($"Không tìm thấy FAQ ID {id}.", "ERR_FAQ_NOT_FOUND");
        _db.Faqs.Remove(entity);
        await _db.SaveChangesAsync(ct);
        await _cache.RemoveAsync(PublicFaqCacheKey, ct);
    }

    private static FaqResponseDto MapFaq(FaqEntity f) => new(
        f.FaqId, f.Category, f.Question, f.Answer, f.SortOrder, f.IsVisible, f.CreatedAt, f.UpdatedAt);
}

public interface INotificationService
{
    Task<long> GetUnreadCountAsync(long userId, CancellationToken ct);
    Task<NotificationListResponseDto> GetMyNotificationsAsync(long userId, int page, int size, CancellationToken ct);
    Task<NotificationReadResponseDto> MarkReadAsync(long userId, long notificationId, CancellationToken ct);
    Task<NotificationReadResponseDto> MarkAllReadAsync(long userId, CancellationToken ct);
    Task DeleteAsync(long userId, long notificationId, CancellationToken ct);
}

public sealed class NotificationService : INotificationService
{
    private readonly IPortalDbContext _db;

    public NotificationService(IPortalDbContext db) => _db = db;

    public Task<long> GetUnreadCountAsync(long userId, CancellationToken ct) =>
        _db.Notifications.AsNoTracking().LongCountAsync(n => n.UserId == userId && !n.IsRead, ct);

    public async Task<NotificationListResponseDto> GetMyNotificationsAsync(
        long userId, int page, int size, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(size, 1, 100);

        var query = _db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        var total = await query.LongCountAsync(ct);
        var unreadCount = await query.LongCountAsync(n => !n.IsRead, ct);

        var rows = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.NotificationId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .Select(n => new NotificationResponseDto(
                n.NotificationId,
                n.OrderId,
                n.Title,
                n.Content,
                n.IsRead,
                n.CreatedAt,
                n.Order != null ? n.Order.OrderCode : null))
            .ToListAsync(ct);

        var pageInfo = PageResponse<NotificationResponseDto>.Of(rows, safePage, safeSize, total);
        return new NotificationListResponseDto(rows, unreadCount, pageInfo);
    }

    public async Task<NotificationReadResponseDto> MarkReadAsync(long userId, long notificationId, CancellationToken ct)
    {
        var entity = await _db.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId && n.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy thông báo.", "ERR_NOTIFICATION_NOT_FOUND");

        var updated = 0;
        if (!entity.IsRead)
        {
            entity.IsRead = true;
            await _db.SaveChangesAsync(ct);
            updated = 1;
        }

        var remaining = await GetUnreadCountAsync(userId, ct);
        return new NotificationReadResponseDto(notificationId, updated, remaining);
    }

    public async Task<NotificationReadResponseDto> MarkAllReadAsync(long userId, CancellationToken ct)
    {
        if (_db.Database.IsRelational())
        {
            var count = await _db.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
            return new NotificationReadResponseDto(null, count, 0);
        }

        var unread = await _db.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ToListAsync(ct);

        foreach (var n in unread)
        {
            n.IsRead = true;
        }
        await _db.SaveChangesAsync(ct);

        return new NotificationReadResponseDto(null, unread.Count, 0);
    }

    public async Task DeleteAsync(long userId, long notificationId, CancellationToken ct)
    {
        var entity = await _db.Notifications
            .FirstOrDefaultAsync(n => n.NotificationId == notificationId && n.UserId == userId, ct)
            ?? throw AppException.NotFound("Không tìm thấy thông báo.", "ERR_NOTIFICATION_NOT_FOUND");

        _db.Notifications.Remove(entity);
        await _db.SaveChangesAsync(ct);
    }
}

public interface ISupportTicketService
{
    Task<List<SupportTicketResponseDto>> GetMyTicketsAsync(long userId, CancellationToken ct);
    Task<SupportTicketResponseDto> CreateTicketAsync(long userId, SupportTicketCreateRequest request, CancellationToken ct);
    Task<AdminSupportTicketListResponseDto> GetAdminTicketsAsync(
        int page, int size, string? status, string? priority, string? search, CancellationToken ct);
    Task<SupportTicketResponseDto> UpdateTicketAsync(
        long staffUserId, long ticketId, SupportTicketResolveRequest request, CancellationToken ct);
}

public sealed class SupportTicketService : ISupportTicketService
{
    private readonly IPortalDbContext _db;

    public SupportTicketService(IPortalDbContext db) => _db = db;

    public async Task<List<SupportTicketResponseDto>> GetMyTicketsAsync(long userId, CancellationToken ct)
    {
        var rows = await _db.SupportTickets
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.HandledBy)
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(MapTicket).ToList();
    }

    public async Task<SupportTicketResponseDto> CreateTicketAsync(
        long userId, SupportTicketCreateRequest request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var priority = string.IsNullOrWhiteSpace(request.Priority)
            ? "MEDIUM"
            : request.Priority.Trim().ToUpperInvariant();

        var entity = new SupportTicketEntity
        {
            UserId = userId,
            Subject = request.Subject!.Trim(),
            Description = request.Description!.Trim(),
            Priority = priority,
            Status = "OPEN",
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.SupportTickets.Add(entity);
        await _db.SaveChangesAsync(ct);

        var loaded = await _db.SupportTickets
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.HandledBy)
            .FirstAsync(t => t.TicketId == entity.TicketId, ct);

        return MapTicket(loaded);
    }

    public async Task<AdminSupportTicketListResponseDto> GetAdminTicketsAsync(
        int page, int size, string? status, string? priority, string? search, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(size, 1, 100);

        var query = _db.SupportTickets
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.HandledBy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(t => t.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(priority) && !priority.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var pr = priority.Trim().ToUpperInvariant();
            query = query.Where(t => t.Priority == pr);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(t =>
                t.Subject.ToLower().Contains(kw)
                || t.Description.ToLower().Contains(kw)
                || t.User.FullName.ToLower().Contains(kw)
                || t.User.Email.ToLower().Contains(kw));
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(t => t.CreatedAt)
            .ThenByDescending(t => t.TicketId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var statusCounts = await _db.SupportTickets
            .AsNoTracking()
            .GroupBy(t => t.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var totalPages = (int)Math.Ceiling(total / (double)safeSize);
        return new AdminSupportTicketListResponseDto
        {
            Content = rows.Select(MapTicket).ToList(),
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            StatusCounts = statusCounts
        };
    }

    public async Task<SupportTicketResponseDto> UpdateTicketAsync(
        long staffUserId, long ticketId, SupportTicketResolveRequest request, CancellationToken ct)
    {
        var entity = await _db.SupportTickets
            .Include(t => t.User)
            .Include(t => t.HandledBy)
            .FirstOrDefaultAsync(t => t.TicketId == ticketId, ct)
            ?? throw AppException.NotFound($"Không tìm thấy phiếu hỗ trợ ID {ticketId}.", "ERR_TICKET_NOT_FOUND");

        var now = DateTime.UtcNow;
        entity.Status = request.Status!.Trim().ToUpperInvariant();
        if (!string.IsNullOrWhiteSpace(request.Priority))
        {
            entity.Priority = request.Priority.Trim().ToUpperInvariant();
        }
        if (request.ResolutionNote is not null)
        {
            entity.ResolutionNote = request.ResolutionNote.Trim();
        }
        entity.HandledByUserId = staffUserId;
        if (entity.Status is "RESOLVED" or "CLOSED")
        {
            entity.ResolvedAt ??= now;
        }
        entity.UpdatedAt = now;

        // Gửi thông báo cho khách biết nhân viên đã phản hồi phiếu hỗ trợ.
        _db.Notifications.Add(new NotificationEntity
        {
            UserId = entity.UserId,
            Title = $"Cập nhật phiếu hỗ trợ #{entity.TicketId}",
            Content = $"Phiếu '{entity.Subject}' đã chuyển trạng thái {entity.Status}.",
            IsRead = false,
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        var refreshed = await _db.SupportTickets
            .AsNoTracking()
            .Include(t => t.User)
            .Include(t => t.HandledBy)
            .FirstAsync(t => t.TicketId == ticketId, ct);
        return MapTicket(refreshed);
    }

    private static SupportTicketResponseDto MapTicket(SupportTicketEntity t) => new(
        t.TicketId,
        t.UserId,
        t.User?.FullName ?? "Khách hàng",
        t.User?.Email,
        t.Subject,
        t.Description,
        t.Priority,
        t.Status,
        t.ResolutionNote,
        t.HandledBy is not null ? $"{t.HandledBy.FullName} ({t.HandledBy.Role})" : null,
        t.ResolvedAt,
        t.CreatedAt,
        t.UpdatedAt);
}

public interface IAdminAuditLogService
{
    Task<AuditLogListResponseDto> GetLogsAsync(
        int page, int size, long? userId, string? action, string? entityName, DateOnly? fromDate, DateOnly? toDate, string? search, CancellationToken ct);
}

public sealed class AdminAuditLogService : IAdminAuditLogService
{
    private readonly IPortalDbContext _db;

    public AdminAuditLogService(IPortalDbContext db) => _db = db;

    public async Task<AuditLogListResponseDto> GetLogsAsync(
        int page, int size, long? userId, string? action, string? entityName, DateOnly? fromDate, DateOnly? toDate, string? search, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(size, 1, 100);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();

        if (userId.HasValue)
        {
            query = query.Where(l => l.UserId == userId.Value);
        }
        if (!string.IsNullOrWhiteSpace(action))
        {
            var act = action.Trim().ToLowerInvariant();
            query = query.Where(l => l.Action.ToLower().Contains(act));
        }
        if (!string.IsNullOrWhiteSpace(entityName))
        {
            var ent = entityName.Trim().ToLowerInvariant();
            query = query.Where(l => l.EntityName.ToLower().Contains(ent));
        }
        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(l => l.CreatedAt >= start);
        }
        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(l => l.CreatedAt <= end);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(l =>
                l.Action.ToLower().Contains(kw)
                || l.EntityName.ToLower().Contains(kw)
                || (l.NewValue != null && l.NewValue.ToLower().Contains(kw))
                || (l.OldValue != null && l.OldValue.ToLower().Contains(kw)));
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.LogId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var userIds = rows.Where(r => r.UserId.HasValue).Select(r => r.UserId!.Value).Distinct().ToList();
        var userMap = userIds.Count == 0
            ? new Dictionary<long, string>()
            : await _db.Users.AsNoTracking()
                .Where(u => userIds.Contains(u.UserId))
                .ToDictionaryAsync(u => u.UserId, u => $"{u.FullName} ({u.Role})", ct);

        var items = rows.Select(l => new AuditLogItemResponseDto(
            l.LogId,
            l.UserId,
            l.UserId.HasValue && userMap.TryGetValue(l.UserId.Value, out var name) ? name : "Hệ thống",
            l.Action,
            l.EntityName,
            l.EntityId,
            l.OldValue,
            l.NewValue,
            DateTime.SpecifyKind(l.CreatedAt, DateTimeKind.Utc).ToString("O"))).ToList();

        var totalPages = (int)Math.Ceiling(total / (double)safeSize);
        return new AuditLogListResponseDto
        {
            Content = items,
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages
        };
    }
}
