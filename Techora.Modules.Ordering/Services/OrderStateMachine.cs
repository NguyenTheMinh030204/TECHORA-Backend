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

        EnqueueOrderNotification(db, order, toStatus, note, now);
    }

    public static void EnqueueOrderNotification(
        TechoraDbContext db, OrderEntity order, string status, string? note, DateTime now)
    {
        if (order.UserId <= 0)
        {
            return;
        }

        var (title, defaultContent) = status.ToUpperInvariant() switch
        {
            "PENDING_PAYMENT" => (
                $"Đơn hàng #{order.OrderCode} đang chờ thanh toán",
                $"Đơn hàng #{order.OrderCode} đã được khởi tạo và giữ chỗ tồn kho. Vui lòng hoàn tất thanh toán trong vòng 30 phút."),
            "WAITING_CONFIRMATION" => string.Equals(order.PaymentStatus, "PAID", StringComparison.OrdinalIgnoreCase)
                ? (
                    $"Thanh toán thành công đơn hàng #{order.OrderCode}",
                    $"TECHORA đã nhận đủ thanh toán cho đơn hàng #{order.OrderCode}. Đơn hàng đang chờ nhân viên xác nhận.")
                : (
                    $"Đã tiếp nhận đơn hàng #{order.OrderCode}",
                    $"Đơn hàng #{order.OrderCode} đã được tiếp nhận và đang chờ nhân viên xác nhận."),
            "CONFIRMED" => (
                $"Đơn hàng #{order.OrderCode} đã được xác nhận",
                $"Nhân viên TECHORA đã xác nhận đơn hàng #{order.OrderCode} và đang chuẩn bị xuất kho."),
            "PREPARING" => (
                $"Đơn hàng #{order.OrderCode} đang được chuẩn bị",
                $"Kho TECHORA đang kiểm tra và đóng gói sản phẩm cho đơn hàng #{order.OrderCode}."),
            "PICKED_UP" => (
                $"Đơn hàng #{order.OrderCode} đã bàn giao vận chuyển",
                $"Đơn hàng #{order.OrderCode} đã được đóng gói và bàn giao cho đơn vị vận chuyển."),
            "SHIPPING" => (
                $"Đơn hàng #{order.OrderCode} đang được giao",
                $"Đơn hàng #{order.OrderCode} đang trên đường giao đến bạn. Vui lòng chú ý điện thoại."),
            "DELIVERED" => (
                $"Đơn hàng #{order.OrderCode} đã giao thành công",
                $"Đơn hàng #{order.OrderCode} đã được giao thành công. Cảm ơn bạn đã mua sắm tại TECHORA!"),
            "COMPLETED" => (
                $"Đơn hàng #{order.OrderCode} đã hoàn tất",
                $"Đơn hàng #{order.OrderCode} đã hoàn tất. Bạn có thể đánh giá sản phẩm trong chi tiết đơn hàng."),
            "RETURNING" => (
                $"Đơn hàng #{order.OrderCode} đang hoàn về kho",
                $"Đơn hàng #{order.OrderCode} đang trong quá trình hoàn về kho TECHORA."),
            "CANCELLED" => (
                $"Đơn hàng #{order.OrderCode} đã bị hủy",
                $"Đơn hàng #{order.OrderCode} đã chuyển sang trạng thái Đã hủy."),
            _ => (
                $"Cập nhật đơn hàng #{order.OrderCode}",
                $"Đơn hàng #{order.OrderCode} vừa cập nhật trạng thái sang {status}.")
        };

        var content = !string.IsNullOrWhiteSpace(note)
            ? $"{defaultContent} ({note.Trim()})"
            : defaultContent;

        db.Notifications.Add(new NotificationEntity
        {
            UserId = order.UserId,
            OrderId = order.OrderId,
            Title = title,
            Content = content,
            IsRead = false,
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
