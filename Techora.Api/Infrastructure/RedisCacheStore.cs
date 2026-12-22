using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

using Techora.Shared.Caching;

namespace Techora.Api.Infrastructure;

public sealed class RedisCacheStore : ICacheStore
{
    private readonly IConnectionMultiplexer? _redis;
    private readonly ILogger<RedisCacheStore> _logger;
    private readonly ConcurrentDictionary<string, (string Json, DateTimeOffset ExpiresAt)> _fallback = new();
    private readonly ConcurrentDictionary<string, (string Token, DateTimeOffset ExpiresAt)> _fallbackLocks = new();
    private readonly object _lockSync = new();
    private int _fallbackWriteOps;

    private const string ReleaseLockLua =
        "if redis.call('get', KEYS[1]) == ARGV[1] then return redis.call('del', KEYS[1]) else return 0 end";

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
        SweepExpiredFallbackPeriodically();
    }

    private void SweepExpiredFallbackPeriodically()
    {
        if ((Interlocked.Increment(ref _fallbackWriteOps) & 0x7F) != 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        foreach (var item in _fallback)
        {
            if (item.Value.ExpiresAt <= now)
            {
                _fallback.TryRemove(item.Key, out _);
            }
        }
        foreach (var lk in _fallbackLocks)
        {
            if (lk.Value.ExpiresAt <= now)
            {
                _fallbackLocks.TryRemove(lk.Key, out _);
            }
        }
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

    public async Task<bool> TryAcquireLockAsync(string key, string token, TimeSpan ttl, CancellationToken ct = default)
    {
        if (_redis is { IsConnected: true })
        {
            try
            {
                return await _redis.GetDatabase().StringSetAsync(key, token, ttl, When.NotExists);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis SET NX lock failed; falling back to in-memory lock.");
            }
        }

        lock (_lockSync)
        {
            var now = DateTimeOffset.UtcNow;
            if (_fallbackLocks.TryGetValue(key, out var existing) && existing.ExpiresAt > now)
            {
                return false;
            }

            _fallbackLocks[key] = (token, now.Add(ttl));
            return true;
        }
    }

    public async Task ReleaseLockAsync(string key, string token, CancellationToken ct = default)
    {
        lock (_lockSync)
        {
            if (_fallbackLocks.TryGetValue(key, out var existing) && existing.Token == token)
            {
                _fallbackLocks.TryRemove(key, out _);
            }
        }

        if (_redis is { IsConnected: true })
        {
            try
            {
                await _redis.GetDatabase().ScriptEvaluateAsync(
                    ReleaseLockLua,
                    keys: [(RedisKey)key],
                    values: [(RedisValue)token]);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Redis lock release failed.");
            }
        }
    }
}
