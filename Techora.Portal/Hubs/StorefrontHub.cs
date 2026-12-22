using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Techora.Shared.Security;

namespace Techora.Portal.Hubs;

[AllowAnonymous]
public sealed class StorefrontHub : Hub
{
    public const string StorefrontGroup = "storefront_all";
    public static string UserGroup(long userId) => $"storefront_user_{userId}";

    public override async Task OnConnectedAsync()
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, StorefrontGroup);

        var rawUserId = Context.User?.FindFirst(SecurityConstants.ClaimUserId)?.Value;
        if (long.TryParse(rawUserId, out var userId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, UserGroup(userId));
        }

        await base.OnConnectedAsync();
    }
}
