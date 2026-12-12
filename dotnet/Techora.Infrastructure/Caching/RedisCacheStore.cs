using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace Techora.Infrastructure.Caching;

public interface ICacheStore
{
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default);
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);
}

public sealed class RedisCacheStore : ICacheStore
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<RedisCacheStore> _logger;
    private readonly ConcurrentDictionary<string, (string Json, DateTimeOffset ExpiresAt)> _fallback = new();

    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    public RedisCacheStore(ILogger<RedisCacheStore> logger, IConnectionMultiplexer? redis = null)
    {
        _logger = logger;
        _redis = redis;
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default)
    {
        var payload = JsonSerializer.Serialize(value, JsonOpts);
        if (_redis is { IsConnected: true })
        {
            try
            {
                await _redis.GetDatabase().StringSetAsync(key, payload, ttl);
                return;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SET failed for key prefix; falling back to in-memory store.");
            }
        }
        _fallback[key] = (payload, DateTimeOffset.UtcNow.Add(ttl));
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken ct = default)
    {
        if (_redis is { IsConnected: true })
        {
            try
            {
                var raw = await _redis.GetDatabase().StringGetAsync(key);
                if (raw.HasValue)
                {
                    return JsonSerializer.Deserialize<T>(raw.ToString(), JsonOpts);
                }
                return default;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis GET failed; checking in-memory fallback.");
            }
        }

        if (_fallback.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return JsonSerializer.Deserialize<T>(entry.Json, JsonOpts);
            }
            _fallback.TryRemove(key, out _);
        }
        return default;
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken ct = default)
    {
        if (_redis is { IsConnected: true })
        {
            try
            {
                return await _redis.GetDatabase().KeyExistsAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis EXISTS failed; checking in-memory fallback.");
            }
        }

        if (_fallback.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt > DateTimeOffset.UtcNow) return true;
            _fallback.TryRemove(key, out _);
        }
        return false;
    }

    public async Task RemoveAsync(string key, CancellationToken ct = default)
    {
        _fallback.TryRemove(key, out _);
        if (_redis is { IsConnected: true })
        {
            try
            {
                await _redis.GetDatabase().KeyDeleteAsync(key);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis DEL failed.");
            }
        }
    }
}
