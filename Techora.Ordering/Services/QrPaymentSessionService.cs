using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using Techora.Shared.Caching;
using Techora.Shared.Options;

namespace Techora.Ordering.Services;

public sealed record QrPaymentTokenPayload(long PaymentId, string OrderCode, DateTime ExpiresAtUtc);

public sealed record QrPaymentRealtimeEventDto(
    string EventId,
    string EventType, // QR_SCANNED | PAID | FAILED
    long OrderId,
    string OrderCode,
    long PaymentId,
    string PaymentStatus,
    string OrderStatus,
    bool QrScanned,
    string? QrScannedAt,
    string Message,
    string Timestamp);

public sealed record QrPaymentSseSubscription(
    Guid SubscriptionId,
    string OrderCode,
    ChannelReader<string> Reader,
    Action Unsubscribe) : IDisposable
{
    public void Dispose() => Unsubscribe();
}

public interface IQrPaymentTokenService
{
    string GenerateToken(long paymentId, string orderCode, DateTime expiresAtUtc);
    bool TryValidateToken(string? token, out QrPaymentTokenPayload? payload, out string errorMessage);
}

public sealed class QrPaymentTokenService : IQrPaymentTokenService
{
    private readonly byte[] _secretBytes;

    public QrPaymentTokenService(IOptions<JwtOptions> jwtOptions)
    {
        var key = jwtOptions.Value.SecretKey;
        _secretBytes = Encoding.UTF8.GetBytes($"TECHORA_QR_PAY::{key}");
    }

    public string GenerateToken(long paymentId, string orderCode, DateTime expiresAtUtc)
    {
        var expUnix = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc)).ToUnixTimeSeconds();
        var rawPayload = $"{paymentId}|{orderCode.Trim().ToUpperInvariant()}|{expUnix}";
        var encodedPayload = Base64UrlEncode(Encoding.UTF8.GetBytes(rawPayload));
        var signature = ComputeSignature(encodedPayload);
        return $"{encodedPayload}.{signature}";
    }

    public bool TryValidateToken(string? token, out QrPaymentTokenPayload? payload, out string errorMessage)
    {
        payload = null;
        errorMessage = "Mã QR thanh toán không hợp lệ.";

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var parts = token.Trim().Split('.');
        if (parts.Length != 2)
        {
            return false;
        }

        var encodedPayload = parts[0];
        var providedSig = parts[1];
        var expectedSig = ComputeSignature(encodedPayload);

        var expectedBytes = Encoding.UTF8.GetBytes(expectedSig);
        var providedBytes = Encoding.UTF8.GetBytes(providedSig);
        if (expectedBytes.Length != providedBytes.Length
            || !CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes))
        {
            errorMessage = "Chữ ký mã QR không hợp lệ hoặc đã bị chỉnh sửa.";
            return false;
        }

        string decoded;
        try
        {
            decoded = Encoding.UTF8.GetString(Base64UrlDecode(encodedPayload));
        }
        catch
        {
            return false;
        }

        var fields = decoded.Split('|');
        if (fields.Length != 3
            || !long.TryParse(fields[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var paymentId)
            || string.IsNullOrWhiteSpace(fields[1])
            || !long.TryParse(fields[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var expUnix))
        {
            return false;
        }

        var expiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(expUnix).UtcDateTime;
        if (expiresAtUtc < DateTime.UtcNow)
        {
            errorMessage = "Mã QR thanh toán đã hết hạn.";
            return false;
        }

        payload = new QrPaymentTokenPayload(paymentId, fields[1], expiresAtUtc);
        errorMessage = string.Empty;
        return true;
    }

    private string ComputeSignature(string encodedPayload)
    {
        using var hmac = new HMACSHA256(_secretBytes);
        var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(encodedPayload));
        return Base64UrlEncode(hash);
    }

    private static string Base64UrlEncode(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static byte[] Base64UrlDecode(string input)
    {
        var padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }
        return Convert.FromBase64String(padded);
    }
}

public interface IQrPaymentRealtimeBroadcaster
{
    Task<string> MarkScannedAsync(long paymentId, CancellationToken ct);
    Task<string?> GetScannedAtAsync(long paymentId, CancellationToken ct);
    QrPaymentSseSubscription Subscribe(string orderCode);
    void Broadcast(QrPaymentRealtimeEventDto evt);
}

public sealed class QrPaymentRealtimeBroadcaster : IQrPaymentRealtimeBroadcaster
{
    private const int MaxConnectionsPerOrder = 10;
    private static readonly TimeSpan ScanStateTtl = TimeSpan.FromMinutes(35);
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private sealed record SubscriberEntry(Guid Id, string OrderCode, Channel<string> Channel);

    private readonly ICacheStore _cache;
    private readonly object _lock = new();
    private readonly Dictionary<string, LinkedList<SubscriberEntry>> _byOrder = new(StringComparer.OrdinalIgnoreCase);

    public QrPaymentRealtimeBroadcaster(ICacheStore cache)
    {
        _cache = cache;
    }

    public async Task<string> MarkScannedAsync(long paymentId, CancellationToken ct)
    {
        var key = BuildScanCacheKey(paymentId);
        var existing = await _cache.GetAsync<string>(key, ct);
        if (!string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        var scannedAt = DateTimeOffset.UtcNow.ToString("O");
        await _cache.SetAsync(key, scannedAt, ScanStateTtl, ct);
        return scannedAt;
    }

    public Task<string?> GetScannedAtAsync(long paymentId, CancellationToken ct) =>
        _cache.GetAsync<string>(BuildScanCacheKey(paymentId), ct);

    public QrPaymentSseSubscription Subscribe(string orderCode)
    {
        var normalized = orderCode.Trim().ToUpperInvariant();
        var channel = Channel.CreateBounded<string>(new BoundedChannelOptions(32)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false
        });

        var entry = new SubscriberEntry(Guid.NewGuid(), normalized, channel);
        var evicted = new List<Channel<string>>();

        lock (_lock)
        {
            if (!_byOrder.TryGetValue(normalized, out var list))
            {
                list = new LinkedList<SubscriberEntry>();
                _byOrder[normalized] = list;
            }

            while (list.Count >= MaxConnectionsPerOrder && list.First is not null)
            {
                var oldest = list.First.Value;
                list.RemoveFirst();
                evicted.Add(oldest.Channel);
            }

            list.AddLast(entry);
        }

        foreach (var ch in evicted)
        {
            ch.Writer.TryComplete();
        }

        var connectedPayload = JsonSerializer.Serialize(
            new { status = "CONNECTED", orderCode = normalized, timestamp = DateTimeOffset.UtcNow.ToString("O") }, JsonOpts);
        channel.Writer.TryWrite($"event: connected\ndata: {connectedPayload}\n\n");

        return new QrPaymentSseSubscription(entry.Id, normalized, channel.Reader, () => RemoveEntry(entry));
    }

    public void Broadcast(QrPaymentRealtimeEventDto evt)
    {
        var normalized = evt.OrderCode.Trim().ToUpperInvariant();
        List<SubscriberEntry> snapshot;
        lock (_lock)
        {
            if (!_byOrder.TryGetValue(normalized, out var list) || list.Count == 0)
            {
                return;
            }
            snapshot = [.. list];
        }

        var json = JsonSerializer.Serialize(evt, JsonOpts);
        var frame = $"id: {evt.EventId}\nevent: payment-update\ndata: {json}\n\n";
        foreach (var sub in snapshot)
        {
            sub.Channel.Writer.TryWrite(frame);
        }
    }

    private void RemoveEntry(SubscriberEntry entry)
    {
        lock (_lock)
        {
            if (_byOrder.TryGetValue(entry.OrderCode, out var list))
            {
                list.Remove(entry);
                if (list.Count == 0)
                {
                    _byOrder.Remove(entry.OrderCode);
                }
            }
        }
        entry.Channel.Writer.TryComplete();
    }

    private static string BuildScanCacheKey(long paymentId) => $"payment:qr:scanned:{paymentId}";
}
