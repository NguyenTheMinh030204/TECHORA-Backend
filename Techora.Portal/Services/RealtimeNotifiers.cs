using Microsoft.AspNetCore.SignalR;
using Techora.Portal.Hubs;
using Techora.Shared.Contracts;

namespace Techora.Portal.Services;

public sealed class SignalRStorefrontRealtimeNotifier : IStorefrontRealtimeNotifier
{
    private readonly IHubContext<StorefrontHub> _hub;

    public SignalRStorefrontRealtimeNotifier(IHubContext<StorefrontHub> hub) => _hub = hub;

    public Task NotifyCatalogUpdatedAsync(
        string domain, string action, long? entityId = null, CancellationToken ct = default) =>
        _hub.Clients.Group(StorefrontHub.StorefrontGroup).SendAsync("StorefrontUpdated", new
        {
            domain,
            action,
            entityId,
            timestamp = DateTimeOffset.UtcNow.ToString("O")
        }, ct);

    public Task NotifyUserOrderUpdatedAsync(
        long userId, long orderId, string orderCode, string status, string paymentStatus, CancellationToken ct = default) =>
        _hub.Clients.Group(StorefrontHub.UserGroup(userId)).SendAsync("OrderUpdated", new
        {
            domain = "ORDERS",
            orderId,
            orderCode,
            status,
            paymentStatus,
            timestamp = DateTimeOffset.UtcNow.ToString("O")
        }, ct);
}

public sealed class PortalAdminRealtimeNotifier : IAdminRealtimeNotifier
{
    private readonly IPortalSseBroadcaster _broadcaster;

    public PortalAdminRealtimeNotifier(IPortalSseBroadcaster broadcaster) => _broadcaster = broadcaster;

    public void Publish(string domain, string action, string? referenceCode = null, string? message = null) =>
        _broadcaster.Broadcast(domain, action, referenceCode, message);
}
