using System.Text.Json;
using Techora.Infrastructure.Persistence;
using Techora.Infrastructure.Persistence.Entities;
using Techora.Shared.Exceptions;

namespace Techora.Modules.Ordering.Services;

public static class OrderStateMachine
{
    private static readonly Dictionary<string, HashSet<string>> AllowedOrderTransitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["PENDING"] = new(StringComparer.OrdinalIgnoreCase) { "PENDING_PAYMENT", "WAITING_CONFIRMATION", "CANCELLED" },
        ["PENDING_PAYMENT"] = new(StringComparer.OrdinalIgnoreCase) { "WAITING_CONFIRMATION", "CANCELLED" },
        ["WAITING_CONFIRMATION"] = new(StringComparer.OrdinalIgnoreCase) { "CONFIRMED", "CANCELLED" },
        ["CONFIRMED"] = new(StringComparer.OrdinalIgnoreCase) { "PREPARING", "PICKED_UP", "SHIPPING", "CANCELLED" },
        ["PREPARING"] = new(StringComparer.OrdinalIgnoreCase) { "PICKED_UP", "SHIPPING", "CANCELLED" },
        ["PICKED_UP"] = new(StringComparer.OrdinalIgnoreCase) { "SHIPPING", "DELIVERED", "COMPLETED", "RETURNING" },
        ["SHIPPING"] = new(StringComparer.OrdinalIgnoreCase) { "PICKED_UP", "DELIVERED", "COMPLETED", "RETURNING" },
        ["DELIVERED"] = new(StringComparer.OrdinalIgnoreCase) { "COMPLETED", "RETURNING" },
        ["RETURNING"] = new(StringComparer.OrdinalIgnoreCase) { "SHIPPING", "CANCELLED" },
        ["COMPLETED"] = new(StringComparer.OrdinalIgnoreCase),
        ["CANCELLED"] = new(StringComparer.OrdinalIgnoreCase)
    };

    private static readonly Dictionary<string, HashSet<string>> AllowedShipmentTransitions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["READY_TO_PICK"] = new(StringComparer.OrdinalIgnoreCase) { "PICKED", "CANCELLED" },
        ["PICKED"] = new(StringComparer.OrdinalIgnoreCase) { "IN_TRANSIT" },
        ["IN_TRANSIT"] = new(StringComparer.OrdinalIgnoreCase) { "DELIVERED", "FAILED_DELIVERY" },
        ["FAILED_DELIVERY"] = new(StringComparer.OrdinalIgnoreCase) { "IN_TRANSIT", "CANCELLED" },
        ["DELIVERED"] = new(StringComparer.OrdinalIgnoreCase),
        ["CANCELLED"] = new(StringComparer.OrdinalIgnoreCase)
    };

    public static bool CanTransitionOrder(string fromStatus, string toStatus) =>
        AllowedOrderTransitions.TryGetValue(fromStatus, out var targets) && targets.Contains(toStatus);

    public static bool CanTransitionShipment(string fromStatus, string toStatus) =>
        AllowedShipmentTransitions.TryGetValue(fromStatus, out var targets) && targets.Contains(toStatus);

    public static void TransitionOrder(
        TechoraDbContext db, OrderEntity order, string toStatus, long? actorUserId, string? note, DateTime now)
    {
        if (string.Equals(order.Status, toStatus, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (!CanTransitionOrder(order.Status, toStatus))
        {
            throw AppException.BadRequest(
                $"Thao tác không hợp lệ đối với trạng thái hiện tại của đơn hàng ({order.Status} -> {toStatus})!",
                "ERR_ORDER_INVALID_STATE");
        }

        var prev = order.Status;
        order.Status = toStatus;
        order.UpdatedAt = now;
        order.Version++;

        db.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.OrderId,
            ChangedByUserId = actorUserId,
            PreviousStatus = prev,
            NewStatus = toStatus,
            Note = note,
            CreatedAt = now
        });
    }

    public static void EnqueueOutbox(
        TechoraDbContext db, string aggregateType, string aggregateId, string eventType, string topic, object payload, DateTime now)
    {
        db.OutboxEvents.Add(new OutboxEventEntity
        {
            AggregateType = aggregateType,
            AggregateId = aggregateId,
            EventType = eventType,
            Topic = topic,
            Payload = JsonSerializer.Serialize(payload),
            Status = "PENDING",
            RetryCount = 0,
            CreatedAt = now
        });
    }

    public static string FormatIsoUtc(DateTime dt) =>
        DateTime.SpecifyKind(dt, DateTimeKind.Utc).ToString("O");

    public static string? FormatIsoUtc(DateTime? dt) =>
        dt.HasValue ? DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc).ToString("O") : null;
}
