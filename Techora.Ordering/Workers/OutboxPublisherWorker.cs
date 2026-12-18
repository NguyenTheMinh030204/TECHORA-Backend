using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Techora.Ordering.Data;

namespace Techora.Ordering.Workers;

public interface IOutboxEventDispatcher
{
    Task DispatchAsync(string topic, string eventType, string aggregateId, string payload, CancellationToken ct);
}

// Dispatcher mặc định chạy in-process để ghi log event outbox khi tắt Kafka.
public sealed class InProcessOutboxEventDispatcher : IOutboxEventDispatcher
{
    private readonly ILogger<InProcessOutboxEventDispatcher> _logger;

    public InProcessOutboxEventDispatcher(ILogger<InProcessOutboxEventDispatcher> logger) => _logger = logger;

    public Task DispatchAsync(string topic, string eventType, string aggregateId, string payload, CancellationToken ct)
    {
        _logger.LogInformation(
            "[Outbox] Dispatched {EventType} (aggregate={AggregateId}) to topic {Topic}",
            eventType, aggregateId, topic);
        return Task.CompletedTask;
    }
}

public interface IOutboxProcessor
{
    Task<int> ProcessPendingBatchAsync(int batchSize = 50, CancellationToken ct = default);
}

public sealed class OutboxProcessor : IOutboxProcessor
{
    private const int MaxRetries = 5;
    private readonly IOrderingDbContext _db;
    private readonly IOutboxEventDispatcher _dispatcher;
    private readonly ILogger<OutboxProcessor> _logger;

    public OutboxProcessor(
        IOrderingDbContext db,
        IOutboxEventDispatcher dispatcher,
        ILogger<OutboxProcessor> logger)
    {
        _db = db;
        _dispatcher = dispatcher;
        _logger = logger;
    }

    public async Task<int> ProcessPendingBatchAsync(int batchSize = 50, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        var pending = await _db.OutboxEvents
            .Where(e => e.Status == "PENDING")
            .OrderBy(e => e.CreatedAt)
            .ThenBy(e => e.Id)
            .Take(Math.Clamp(batchSize, 1, 200))
            .ToListAsync(ct);

        if (pending.Count == 0)
        {
            return 0;
        }

        var processedCount = 0;
        foreach (var evt in pending)
        {
            ct.ThrowIfCancellationRequested();
            evt.ClaimedAt = now;

            try
            {
                await _dispatcher.DispatchAsync(evt.Topic, evt.EventType, evt.AggregateId, evt.Payload, ct);
                evt.Status = "PROCESSED";
                evt.ProcessedAt = DateTime.UtcNow;
                evt.LastError = null;
                processedCount++;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                evt.RetryCount++;
                evt.LastError = ex.Message.Length > 480 ? ex.Message[..480] : ex.Message;
                if (evt.RetryCount >= MaxRetries)
                {
                    evt.Status = "FAILED";
                    _logger.LogError(ex, "Outbox event #{EventId} moved to FAILED after {Retries} retries.", evt.Id, evt.RetryCount);
                }
                else
                {
                    evt.Status = "PENDING";
                    _logger.LogWarning(ex, "Outbox event #{EventId} dispatch failed (attempt {Retries}/{Max}).", evt.Id, evt.RetryCount, MaxRetries);
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        return processedCount;
    }
}

public sealed class OutboxPublisherBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostEnvironment _env;
    private readonly ILogger<OutboxPublisherBackgroundService> _logger;

    public OutboxPublisherBackgroundService(
        IServiceScopeFactory scopeFactory,
        IHostEnvironment env,
        ILogger<OutboxPublisherBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _env = env;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_env.IsEnvironment("Testing"))
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();
                await processor.ProcessPendingBatchAsync(50, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OutboxPublisherBackgroundService encountered an unhandled error.");
            }
        }
    }
}
