using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using System.Text.Json;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Techora.Portal.Data;
using Techora.Portal.Entities;
using Techora.Portal.DTOs;
using Techora.Portal.Hubs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;
using Techora.Shared.Security;

namespace Techora.Portal.Services;

public interface IChatService
{
    Task<ChatConversationDto> GetOrCreateMyConversationAsync(long customerId, CancellationToken ct = default);
    Task<ChatMessagesPageDto> GetMessagesAsync(long userId, string role, long conversationId, long? beforeMessageId, int limit, CancellationToken ct = default);
    Task<ChatMessageDto> SendMessageAsync(long userId, string role, long conversationId, ChatSendMessageRequest request, CancellationToken ct = default);
    Task<ChatConversationDto> MarkAsReadAsync(long userId, string role, long conversationId, CancellationToken ct = default);

    Task<AdminChatConversationListResponseDto> GetStaffConversationsAsync(string? status, string? search, int page, int size, CancellationToken ct = default);
    Task<ChatConversationDto> ClaimConversationAsync(long staffId, long conversationId, CancellationToken ct = default);
    Task<ChatConversationDto> CloseConversationAsync(long staffId, long conversationId, CancellationToken ct = default);
    Task<ChatCustomerContextDto> GetCustomerContextAsync(long conversationId, CancellationToken ct = default);
}

public sealed class ChatService : IChatService
{
    private static readonly HashSet<string> AllowedMessageTypes = ["TEXT", "IMAGE", "PRODUCT_CARD", "ORDER_CARD"];
    private static readonly SemaphoreSlim CreateConvLock = new(1, 1);

    private readonly IPortalDbContext _db;
    private readonly IHubContext<ChatHub> _hub;

    public ChatService(IPortalDbContext db, IHubContext<ChatHub> hub)
    {
        _db = db;
        _hub = hub;
    }

    public async Task<ChatConversationDto> GetOrCreateMyConversationAsync(long customerId, CancellationToken ct = default)
    {
        var customer = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == customerId, ct)
            ?? throw AppException.NotFound("Không tìm thấy thông tin người dùng.");

        if (customer.Role != UserRole.CUSTOMER)
        {
            throw AppException.Forbidden("Chỉ tài khoản khách hàng mới có thể tạo phiên trò chuyện hỗ trợ.");
        }

        var existing = await _db.ChatConversations
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .OrderByDescending(c => c.LastMessageAt)
            .FirstOrDefaultAsync(c => c.CustomerId == customerId, ct);

        if (existing is not null)
        {
            return MapConversation(existing);
        }

        var now = DateTime.UtcNow;
        await CreateConvLock.WaitAsync(ct);
        try
        {
            var existingRetry = await _db.ChatConversations
                .Include(c => c.Customer)
                .Include(c => c.AssignedStaff)
                .OrderByDescending(c => c.LastMessageAt)
                .FirstOrDefaultAsync(c => c.CustomerId == customerId, ct);

            if (existingRetry is not null)
            {
                return MapConversation(existingRetry);
            }

            var conv = new ChatConversationEntity
            {
                CustomerId = customerId,
                Status = "OPEN",
                LastMessagePreview = "Xin chào! TECHORA sẵn sàng hỗ trợ bạn.",
                LastMessageAt = now,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.ChatConversations.Add(conv);
            await _db.SaveChangesAsync(ct);

            var welcomeMsg = new ChatMessageEntity
            {
                ConversationId = conv.ConversationId,
                SenderId = null,
                SenderRole = "SYSTEM",
                MessageType = "TEXT",
                Content = $"Xin chào {customer.FullName}! Bạn cần tư vấn sản phẩm, kiểm tra đơn hàng hay hỗ trợ bảo hành? Hãy nhắn tin để nhân viên TECHORA hỗ trợ ngay nhé.",
                IsRead = true,
                CreatedAt = now
            };
            _db.ChatMessages.Add(welcomeMsg);
            await _db.SaveChangesAsync(ct);

            conv.Customer = customer;
            return MapConversation(conv);
        }
        finally
        {
            CreateConvLock.Release();
        }
    }

    public async Task<ChatMessagesPageDto> GetMessagesAsync(
        long userId, string role, long conversationId, long? beforeMessageId, int limit, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        EnsureConversationAccess(conv, userId, role);

        var pageLimit = Math.Clamp(limit, 1, 100);
        var query = _db.ChatMessages
            .AsNoTracking()
            .Include(m => m.Sender)
            .Where(m => m.ConversationId == conversationId);

        if (beforeMessageId.HasValue && beforeMessageId.Value > 0)
        {
            query = query.Where(m => m.MessageId < beforeMessageId.Value);
        }

        var rows = await query
            .OrderByDescending(m => m.MessageId)
            .Take(pageLimit + 1)
            .ToListAsync(ct);

        var hasMore = rows.Count > pageLimit;
        if (hasMore)
        {
            rows = rows.Take(pageLimit).ToList();
        }

        rows.Reverse();
        var messages = rows.Select(MapMessage).ToList();
        return new ChatMessagesPageDto(MapConversation(conv), messages, hasMore);
    }

    public async Task<ChatMessageDto> SendMessageAsync(
        long userId, string role, long conversationId, ChatSendMessageRequest request, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        EnsureConversationAccess(conv, userId, role);

        var sender = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId, ct)
            ?? throw AppException.Unauthorized("Tài khoản không tồn tại.");

        var normalizedRole = NormalizeRole(role);
        var msgType = string.IsNullOrWhiteSpace(request.MessageType)
            ? "TEXT"
            : request.MessageType.Trim().ToUpperInvariant();

        if (!AllowedMessageTypes.Contains(msgType))
        {
            throw AppException.BadRequest("Loại tin nhắn không hợp lệ.");
        }

        var content = (request.Content ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(content))
        {
            throw AppException.BadRequest("Nội dung tin nhắn không được để trống.");
        }

        string? validatedMetadataJson = null;
        if (!string.IsNullOrWhiteSpace(request.MetadataJson))
        {
            validatedMetadataJson = await ValidateAndEnrichMetadataAsync(
                msgType, request.MetadataJson, conv.CustomerId, ct);
        }

        var now = DateTime.UtcNow;
        var isStaffSender = IsStaff(normalizedRole);

        // Reopen closed conversations automatically when customer sends a follow-up message.
        if (!isStaffSender && string.Equals(conv.Status, "CLOSED", StringComparison.OrdinalIgnoreCase))
        {
            conv.Status = conv.AssignedStaffId.HasValue ? "ASSIGNED" : "OPEN";
        }
        else if (isStaffSender && (conv.AssignedStaffId is null || string.Equals(conv.Status, "OPEN", StringComparison.OrdinalIgnoreCase)))
        {
            conv.AssignedStaffId = userId;
            conv.AssignedStaff = sender;
            conv.Status = "ASSIGNED";
        }

        var msg = new ChatMessageEntity
        {
            ConversationId = conv.ConversationId,
            SenderId = userId,
            SenderRole = normalizedRole,
            MessageType = msgType,
            Content = content,
            MetadataJson = validatedMetadataJson,
            IsRead = false,
            CreatedAt = now
        };
        _db.ChatMessages.Add(msg);

        conv.LastMessagePreview = BuildPreview(msgType, content);
        conv.LastMessageAt = now;
        conv.UpdatedAt = now;

        if (isStaffSender)
        {
            conv.CustomerUnreadCount += 1;
        }
        else
        {
            conv.StaffUnreadCount += 1;
        }

        await _db.SaveChangesAsync(ct);

        msg.Sender = sender;
        var messageDto = MapMessage(msg);
        var convDto = MapConversation(conv);

        await BroadcastMessageAndConversationAsync(convDto, messageDto, ct);
        return messageDto;
    }

    public async Task<ChatConversationDto> MarkAsReadAsync(
        long userId, string role, long conversationId, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        EnsureConversationAccess(conv, userId, role);

        var isStaffViewer = IsStaff(NormalizeRole(role));
        var now = DateTime.UtcNow;

        if (isStaffViewer)
        {
            conv.StaffUnreadCount = 0;
            if (_db.Database.IsRelational())
            {
                await _db.ChatMessages
                    .Where(m => m.ConversationId == conversationId && !m.IsRead && m.SenderRole == SecurityConstants.RoleCustomer)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsRead, true), ct);
            }
            else
            {
                var unreadCustomerMsgs = await _db.ChatMessages
                    .Where(m => m.ConversationId == conversationId && !m.IsRead && m.SenderRole == SecurityConstants.RoleCustomer)
                    .ToListAsync(ct);
                foreach (var m in unreadCustomerMsgs) m.IsRead = true;
            }
        }
        else
        {
            conv.CustomerUnreadCount = 0;
            if (_db.Database.IsRelational())
            {
                await _db.ChatMessages
                    .Where(m => m.ConversationId == conversationId && !m.IsRead && m.SenderRole != SecurityConstants.RoleCustomer)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.IsRead, true), ct);
            }
            else
            {
                var unreadStaffMsgs = await _db.ChatMessages
                    .Where(m => m.ConversationId == conversationId && !m.IsRead && m.SenderRole != SecurityConstants.RoleCustomer)
                    .ToListAsync(ct);
                foreach (var m in unreadStaffMsgs) m.IsRead = true;
            }
        }

        conv.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var convDto = MapConversation(conv);
        await _hub.Clients.Group(ChatHub.ConversationGroup(conversationId)).SendAsync("MessagesRead", new
        {
            conversationId,
            readerRole = NormalizeRole(role),
            readAt = now
        }, ct);
        await _hub.Clients.Group(ChatHub.StaffRoomGroup).SendAsync("ConversationUpdated", convDto, ct);
        await _hub.Clients.Group(ChatHub.UserGroup(conv.CustomerId)).SendAsync("ConversationUpdated", convDto, ct);

        return convDto;
    }

    public async Task<AdminChatConversationListResponseDto> GetStaffConversationsAsync(
        string? status, string? search, int page, int size, CancellationToken ct = default)
    {
        var baseQuery = _db.ChatConversations
            .AsNoTracking()
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .Where(c => c.Customer.Role == UserRole.CUSTOMER);

        var statusCountsRaw = await _db.ChatConversations
            .AsNoTracking()
            .Where(c => c.Customer.Role == UserRole.CUSTOMER)
            .GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToListAsync(ct);

        var statusCounts = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["OPEN"] = 0,
            ["ASSIGNED"] = 0,
            ["CLOSED"] = 0
        };
        foreach (var item in statusCountsRaw)
        {
            statusCounts[item.Status] = item.Count;
        }

        var totalUnreadForStaff = await _db.ChatConversations
            .AsNoTracking()
            .Where(c => c.Customer.Role == UserRole.CUSTOMER)
            .SumAsync(c => (long)c.StaffUnreadCount, ct);

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            baseQuery = baseQuery.Where(c => c.Status == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            baseQuery = baseQuery.Where(c =>
                c.Customer.FullName.ToLower().Contains(term) ||
                c.Customer.Email.ToLower().Contains(term) ||
                (c.Customer.Phone != null && c.Customer.Phone.ToLower().Contains(term)) ||
                (c.LastMessagePreview != null && c.LastMessagePreview.ToLower().Contains(term)));
        }

        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(size, 1, 100);
        var totalElements = await baseQuery.LongCountAsync(ct);
        var totalPages = totalElements == 0 ? 0 : (int)Math.Ceiling(totalElements / (double)safeSize);

        var rows = await baseQuery
            .OrderByDescending(c => c.LastMessageAt)
            .ThenByDescending(c => c.ConversationId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        return new AdminChatConversationListResponseDto
        {
            Content = rows.Select(MapConversation).ToList(),
            Page = safePage,
            Size = safeSize,
            TotalElements = totalElements,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            StatusCounts = statusCounts,
            TotalUnreadForStaff = totalUnreadForStaff
        };
    }

    public async Task<ChatConversationDto> ClaimConversationAsync(long staffId, long conversationId, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        var staff = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == staffId, ct)
            ?? throw AppException.Unauthorized("Tài khoản nhân viên không tồn tại.");

        var now = DateTime.UtcNow;
        conv.AssignedStaffId = staffId;
        conv.AssignedStaff = staff;
        conv.Status = "ASSIGNED";
        conv.UpdatedAt = now;

        var sysMsg = new ChatMessageEntity
        {
            ConversationId = conv.ConversationId,
            SenderId = null,
            SenderRole = "SYSTEM",
            MessageType = "TEXT",
            Content = $"Nhân viên {staff.FullName} đã tiếp nhận hỗ trợ cuộc hội thoại.",
            IsRead = true,
            CreatedAt = now
        };
        _db.ChatMessages.Add(sysMsg);
        await _db.SaveChangesAsync(ct);

        var convDto = MapConversation(conv);
        await BroadcastMessageAndConversationAsync(convDto, MapMessage(sysMsg), ct);
        return convDto;
    }

    public async Task<ChatConversationDto> CloseConversationAsync(long staffId, long conversationId, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .Include(c => c.Customer)
            .Include(c => c.AssignedStaff)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        var staff = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == staffId, ct)
            ?? throw AppException.Unauthorized("Tài khoản nhân viên không tồn tại.");

        var now = DateTime.UtcNow;
        conv.Status = "CLOSED";
        conv.StaffUnreadCount = 0;
        conv.UpdatedAt = now;

        var sysMsg = new ChatMessageEntity
        {
            ConversationId = conv.ConversationId,
            SenderId = null,
            SenderRole = "SYSTEM",
            MessageType = "TEXT",
            Content = $"Phiên hỗ trợ đã được đóng bởi {staff.FullName}. Bạn có thể nhắn lại bất cứ lúc nào nếu cần hỗ trợ thêm.",
            IsRead = true,
            CreatedAt = now
        };
        _db.ChatMessages.Add(sysMsg);
        await _db.SaveChangesAsync(ct);

        var convDto = MapConversation(conv);
        await BroadcastMessageAndConversationAsync(convDto, MapMessage(sysMsg), ct);
        return convDto;
    }

    public async Task<ChatCustomerContextDto> GetCustomerContextAsync(long conversationId, CancellationToken ct = default)
    {
        var conv = await _db.ChatConversations
            .AsNoTracking()
            .Include(c => c.Customer)
            .FirstOrDefaultAsync(c => c.ConversationId == conversationId, ct)
            ?? throw AppException.NotFound("Không tìm thấy cuộc hội thoại.");

        var orders = await _db.Orders
            .AsNoTracking()
            .Where(o => o.UserId == conv.CustomerId)
            .OrderByDescending(o => o.CreatedAt)
            .Take(5)
            .Select(o => new ChatCustomerOrderSummaryDto(
                o.OrderId,
                o.OrderCode,
                o.Status,
                o.PaymentStatus,
                o.FinalAmount,
                o.CreatedAt))
            .ToListAsync(ct);

        return new ChatCustomerContextDto(
            conv.Customer.UserId,
            conv.Customer.FullName,
            conv.Customer.Email,
            conv.Customer.Phone,
            conv.Customer.CreatedAt,
            orders);
    }

    private async Task<string?> ValidateAndEnrichMetadataAsync(
        string msgType, string rawJson, long conversationCustomerId, CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(rawJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw AppException.BadRequest("Dữ liệu đính kèm không hợp lệ.");
            }

            if (msgType == "ORDER_CARD" && doc.RootElement.TryGetProperty("orderId", out var orderIdEl) && orderIdEl.TryGetInt64(out var orderId))
            {
                var order = await _db.Orders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(o => o.OrderId == orderId && o.UserId == conversationCustomerId, ct)
                    ?? throw AppException.BadRequest("Đơn hàng đính kèm không thuộc tài khoản của cuộc hội thoại này.");

                return JsonSerializer.Serialize(new
                {
                    orderId = order.OrderId,
                    orderCode = order.OrderCode,
                    status = order.Status,
                    paymentStatus = order.PaymentStatus,
                    finalAmount = order.FinalAmount,
                    createdAt = order.CreatedAt
                });
            }

            return doc.RootElement.GetRawText();
        }
        catch (JsonException)
        {
            throw AppException.BadRequest("Định dạng dữ liệu đính kèm không hợp lệ.");
        }
    }

    private async Task BroadcastMessageAndConversationAsync(
        ChatConversationDto convDto, ChatMessageDto messageDto, CancellationToken ct)
    {
        await _hub.Clients.Group(ChatHub.ConversationGroup(convDto.ConversationId))
            .SendAsync("ReceiveMessage", messageDto, ct);
        await _hub.Clients.Group(ChatHub.StaffRoomGroup)
            .SendAsync("ConversationUpdated", convDto, ct);
        await _hub.Clients.Group(ChatHub.UserGroup(convDto.CustomerId))
            .SendAsync("ConversationUpdated", convDto, ct);
    }

    private static void EnsureConversationAccess(ChatConversationEntity conv, long userId, string role)
    {
        var normalized = NormalizeRole(role);
        if (IsStaff(normalized))
        {
            return;
        }
        if (normalized == SecurityConstants.RoleCustomer && conv.CustomerId == userId)
        {
            return;
        }
        throw AppException.Forbidden("Bạn không có quyền truy cập cuộc hội thoại này.");
    }

    private static string NormalizeRole(string role) =>
        string.IsNullOrWhiteSpace(role) ? SecurityConstants.RoleCustomer : role.Trim().ToUpperInvariant();

    private static bool IsStaff(string role) =>
        role == SecurityConstants.RoleStaff;

    private static string BuildPreview(string msgType, string content)
    {
        var raw = msgType switch
        {
            "IMAGE" => "[Hình ảnh] " + content,
            "PRODUCT_CARD" => "[Sản phẩm] " + content,
            "ORDER_CARD" => "[Đơn hàng] " + content,
            _ => content
        };
        return raw.Length <= 160 ? raw : raw[..157] + "...";
    }

    private static DateTime AsUtc(DateTime dt) =>
        dt.Kind == DateTimeKind.Utc ? dt : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

    private static ChatConversationDto MapConversation(ChatConversationEntity c) => new(
        c.ConversationId,
        c.CustomerId,
        c.Customer?.FullName ?? $"Khách hàng #{c.CustomerId}",
        c.Customer?.Email,
        c.Customer?.Phone,
        c.AssignedStaffId,
        c.AssignedStaff?.FullName,
        c.Status,
        c.LastMessagePreview,
        AsUtc(c.LastMessageAt),
        c.CustomerUnreadCount,
        c.StaffUnreadCount,
        AsUtc(c.CreatedAt),
        AsUtc(c.UpdatedAt));

    private static ChatMessageDto MapMessage(ChatMessageEntity m)
    {
        var senderName = m.SenderRole == "SYSTEM"
            ? "Hệ thống TECHORA"
            : m.Sender?.FullName ?? (IsStaff(m.SenderRole) ? "Tư vấn viên TECHORA" : "Khách hàng");

        return new ChatMessageDto(
            m.MessageId,
            m.ConversationId,
            m.SenderId,
            senderName,
            m.SenderRole,
            m.MessageType,
            m.Content,
            m.MetadataJson,
            m.IsRead,
            AsUtc(m.CreatedAt));
    }
}
