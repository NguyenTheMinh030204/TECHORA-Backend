using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using System.Text.Json;
using System.Threading.Channels;
using Techora.Portal.DTOs;

namespace Techora.Portal.Services;

public sealed record PortalSseSubscription(
    Guid SubscriptionId,
    long UserId,
    ChannelReader<string> Reader,
    Action Unsubscribe) : IDisposable
{
    public void Dispose() => Unsubscribe();
}

// Quản lý kênh pub/sub SSE cho từng client bằng Channel có giới hạn, xuất frame khớp với portalRealtime.ts bên Frontend.
public interface IPortalSseBroadcaster
{
    PortalSseSubscription Subscribe(long userId);
    void Broadcast(string domain, string action, string? referenceCode = null, string? message = null);
    int ActiveConnections { get; }
}

public sealed class PortalSseBroadcaster : IPortalSseBroadcaster
{
    private const int MaxGlobalConnections = 200;
    private const int MaxConnectionsPerUser = 5;
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private sealed record SubscriberEntry(Guid Id, long UserId, Channel<string> Channel);

    private readonly object _lock = new();
    private readonly LinkedList<SubscriberEntry> _entries = new();
    private readonly Dictionary<long, LinkedList<SubscriberEntry>> _byUser = new();

    public int ActiveConnections
    {
        get
        {
            lock (_lock) return _entries.Count;
        }
    }

    public PortalSseSubscription Subscribe(long userId)
    {
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(64)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        var entry = new SubscriberEntry(Guid.NewGuid(), userId, channel);
        var evicted = new List<Channel<string>>();

        lock (_lock)
        {
            if (!_byUser.TryGetValue(userId, out var userList))
            {
                userList = new LinkedList<SubscriberEntry>();
                _byUser[userId] = userList;
            }

            while (userList.Count >= MaxConnectionsPerUser && userList.First is not null)
            {
                var oldest = userList.First.Value;
                userList.RemoveFirst();
                _entries.Remove(oldest);
                evicted.Add(oldest.Channel);
            }

            while (_entries.Count >= MaxGlobalConnections && _entries.First is not null)
            {
                var oldest = _entries.First.Value;
                _entries.RemoveFirst();
                RemoveFromUserMapLocked(oldest);
                evicted.Add(oldest.Channel);
            }

            _entries.AddLast(entry);
            userList.AddLast(entry);
        }

        foreach (var ch in evicted)
        {
            ch.Writer.TryComplete();
        }

        var connectedPayload = JsonSerializer.Serialize(
            new { status = "CONNECTED", timestamp = DateTimeOffset.UtcNow.ToString("O") }, JsonOpts);
        channel.Writer.TryWrite($"event: connected\ndata: {connectedPayload}\n\n");

        return new PortalSseSubscription(entry.Id, userId, channel.Reader, () => RemoveEntry(entry));
    }

    public void Broadcast(string domain, string action, string? referenceCode = null, string? message = null)
    {
        var evt = new PortalRealtimeEventDto(
            Guid.NewGuid().ToString("N"),
            domain,
            action,
            referenceCode,
            message,
            DateTimeOffset.UtcNow.ToString("O"));

        var json = JsonSerializer.Serialize(evt, JsonOpts);
        var frame = $"id: {evt.EventId}\nevent: portal-update\ndata: {json}\n\n";

        List<SubscriberEntry> snapshot;
        lock (_lock)
        {
            if (_entries.Count == 0) return;
            snapshot = [.. _entries];
        }

        foreach (var sub in snapshot)
        {
            sub.Channel.Writer.TryWrite(frame);
        }
    }

    private void RemoveEntry(SubscriberEntry entry)
    {
        lock (_lock)
        {
            _entries.Remove(entry);
            RemoveFromUserMapLocked(entry);
        }
        entry.Channel.Writer.TryComplete();
    }

    private void RemoveFromUserMapLocked(SubscriberEntry entry)
    {
        if (!_byUser.TryGetValue(entry.UserId, out var userList)) return;
        userList.Remove(entry);
        if (userList.Count == 0)
        {
            _byUser.Remove(entry.UserId);
        }
    }
}
