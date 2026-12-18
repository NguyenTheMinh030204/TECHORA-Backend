using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Techora.Infrastructure.Persistence;
using Techora.Shared.Security;

namespace Techora.Modules.Portal.Hubs;

[Authorize]
public sealed class ChatHub : Hub
{
    private readonly TechoraDbContext _db;

    public ChatHub(TechoraDbContext db) => _db = db;

    public override async Task OnConnectedAsync()
    {
        var userId = GetUserId();
        var role = GetUserRole();

        await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        if (IsStaff(role))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, StaffRoomGroup);
        }

        await base.OnConnectedAsync();
    }

    public async Task JoinConversation(long conversationId)
    {
        var userId = GetUserId();
        var role = GetUserRole();

        if (!IsStaff(role))
        {
            var isOwner = await _db.ChatConversations
                .AsNoTracking()
                .AnyAsync(c => c.ConversationId == conversationId && c.CustomerId == userId);

            if (!isOwner)
            {
                throw new HubException("Bạn không có quyền truy cập cuộc hội thoại này.");
            }
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, ConversationGroup(conversationId));
    }

    public Task LeaveConversation(long conversationId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, ConversationGroup(conversationId));

    public async Task SendTyping(long conversationId, bool isTyping)
    {
        var userId = GetUserId();
        var role = GetUserRole();

        if (!IsStaff(role))
        {
            var isOwner = await _db.ChatConversations
                .AsNoTracking()
                .AnyAsync(c => c.ConversationId == conversationId && c.CustomerId == userId);
            if (!isOwner)
            {
                throw new HubException("Bạn không có quyền truy cập cuộc hội thoại này.");
            }
        }

        await Clients.OthersInGroup(ConversationGroup(conversationId)).SendAsync("UserTyping", new
        {
            conversationId,
            userId,
            senderRole = role,
            isTyping
        });
    }

    public const string StaffRoomGroup = "staff_room";
    public static string UserGroup(long userId) => $"user_{userId}";
    public static string ConversationGroup(long conversationId) => $"conversation_{conversationId}";

    private long GetUserId()
    {
        var raw = Context.User?.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        return long.TryParse(raw, out var id)
            ? id
            : throw new HubException("Phiên đăng nhập không hợp lệ.");
    }

    private string GetUserRole() =>
        Context.User?.FindFirst(ClaimTypes.Role)?.Value?.ToUpperInvariant() ?? SecurityConstants.RoleCustomer;

    private static bool IsStaff(string role) =>
        role == SecurityConstants.RoleStaff;
}
