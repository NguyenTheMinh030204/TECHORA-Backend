namespace Techora.Shared.Caching;

public interface ICacheStore
{
    Task SetAsync<T>(string key, T value, TimeSpan ttl, CancellationToken ct = default);
    Task<T?> GetAsync<T>(string key, CancellationToken ct = default);
    Task<bool> ExistsAsync(string key, CancellationToken ct = default);
    Task RemoveAsync(string key, CancellationToken ct = default);

    /// <summary>
    /// Atomically acquires a short-lived distributed lock (Redis SET NX EX or in-memory fallback).
    /// </summary>
    Task<bool> TryAcquireLockAsync(string key, string token, TimeSpan ttl, CancellationToken ct = default);

    /// <summary>
    /// Releases a previously acquired lock only if the stored token still matches.
    /// </summary>
    Task ReleaseLockAsync(string key, string token, CancellationToken ct = default);
}
