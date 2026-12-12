using Microsoft.Extensions.Options;
using Techora.Shared.Exceptions;
using Techora.Shared.Options;

namespace Techora.Modules.Commerce.Services;

/// <summary>
/// Bulkhead (SemaphoreSlim) and circuit breaker guard protecting inventory reservation
/// operations against downstream DB saturation, mirroring Java's order.inventory.resilience.
/// </summary>
public interface IInventoryResilienceGuard
{
    Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct);
}

public sealed class InventoryResilienceGuard : IInventoryResilienceGuard, IDisposable
{
    private readonly InventoryResilienceOptions _options;
    private readonly SemaphoreSlim _bulkhead;
    private readonly object _circuitLock = new();

    private int _consecutiveFailures;
    private DateTimeOffset? _openUntilUtc;

    public InventoryResilienceGuard(IOptions<InventoryResilienceOptions> options)
    {
        _options = options.Value;
        var maxConcurrent = Math.Max(1, _options.MaxConcurrent);
        _bulkhead = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public async Task<T> ExecuteAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct)
    {
        if (!_options.Enabled)
        {
            return await operation(ct);
        }

        EnsureCircuitClosed();

        var timeout = TimeSpan.FromMilliseconds(Math.Max(50, _options.AcquireTimeoutMs));
        var acquired = await _bulkhead.WaitAsync(timeout, ct);
        if (!acquired)
        {
            throw new AppException(
                503,
                "INVENTORY_BULKHEAD_FULL",
                "Hệ thống kho đang quá tải, vui lòng thử lại sau giây lát.");
        }

        try
        {
            var result = await operation(ct);
            RecordSuccess();
            return result;
        }
        catch (AppException)
        {
            // Business errors (e.g. insufficient stock) do not trip the infrastructure circuit breaker.
            throw;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception)
        {
            RecordFailure();
            throw;
        }
        finally
        {
            _bulkhead.Release();
        }
    }

    private void EnsureCircuitClosed()
    {
        lock (_circuitLock)
        {
            if (_openUntilUtc.HasValue && DateTimeOffset.UtcNow < _openUntilUtc.Value)
            {
                throw new AppException(
                    503,
                    "INVENTORY_CIRCUIT_OPEN",
                    "Dịch vụ kho tạm thời gián đoạn để bảo vệ hệ thống, vui lòng thử lại sau.");
            }

            if (_openUntilUtc.HasValue && DateTimeOffset.UtcNow >= _openUntilUtc.Value)
            {
                _openUntilUtc = null;
                _consecutiveFailures = 0;
            }
        }
    }

    private void RecordSuccess()
    {
        lock (_circuitLock)
        {
            _consecutiveFailures = 0;
            _openUntilUtc = null;
        }
    }

    private void RecordFailure()
    {
        lock (_circuitLock)
        {
            _consecutiveFailures++;
            var threshold = Math.Max(1, _options.FailureThreshold);
            if (_consecutiveFailures >= threshold)
            {
                _openUntilUtc = DateTimeOffset.UtcNow.AddMilliseconds(Math.Max(1000, _options.OpenDurationMs));
            }
        }
    }

    public void Dispose() => _bulkhead.Dispose();
}
