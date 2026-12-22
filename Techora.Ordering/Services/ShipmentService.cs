using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Techora.Ordering.Data;
using Techora.Commerce.Services;
using Techora.Ordering.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Ordering.Services;

public interface IShipmentService
{
    Task<ShipmentTrackResponseDto> TrackShipmentAsync(string trackingCode, string? phone, CancellationToken ct);
    Task<PageResponse<AdminShipmentItemResponseDto>> GetAdminShipmentsAsync(
        int page, int size, string? carrier, string? status, string? search, CancellationToken ct);
    Task<Dictionary<string, long>> GetAdminShipmentSummaryAsync(CancellationToken ct);
    Task<ShipmentStatusSyncResponseDto> UpdateShipmentStatusAsync(
        long staffUserId, long shipmentId, ShipmentStatusUpdateRequest request, CancellationToken ct);
    Task<ShipmentFailDeliveryResponseDto> FailDeliveryAsync(
        long staffUserId, long shipmentId, ShipmentFailDeliveryRequest request, CancellationToken ct);
}

public sealed class ShipmentService : IShipmentService
{
    private readonly IOrderingDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;
    private readonly IImeiManager? _imeiManager;

    public ShipmentService(
        IOrderingDbContext db,
        IStockReservationService stockReservation,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null,
        IImeiManager? imeiManager = null)
    {
        _db = db;
        _stockReservation = stockReservation;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
        _imeiManager = imeiManager;
    }

    public async Task<ShipmentTrackResponseDto> TrackShipmentAsync(string trackingCode, string? phone, CancellationToken ct)
    {
        var code = trackingCode.Trim();
        var shipment = await _db.Shipments
            .AsNoTracking()
            .AsSplitQuery()
            .Include(s => s.Order)
                .ThenInclude(o => o.Items)
            .Include(s => s.Order)
                .ThenInclude(o => o.StatusHistory)
            .FirstOrDefaultAsync(s => s.TrackingNumber == code, ct)
            ?? throw AppException.NotFound($"Không tìm thấy vận đơn '{code}'!", "ERR_SHIPMENT_NOT_FOUND");

        var hasPhoneParam = !string.IsNullOrWhiteSpace(phone);
        if (hasPhoneParam
            && !string.Equals(shipment.RecipientPhone?.Trim(), phone!.Trim(), StringComparison.Ordinal))
        {
            throw AppException.Forbidden("Số điện thoại không khớp với thông tin vận đơn.");
        }

        var timeline = shipment.Order.StatusHistory
            .OrderByDescending(h => h.CreatedAt)
            .Select(h => new ShipmentTimelineItemDto(
                h.NewStatus,
                h.Note ?? $"Cập nhật trạng thái {h.NewStatus}",
                OrderStateMachine.FormatIsoUtc(h.CreatedAt)))
            .ToList();

        // Ẩn tên người nhận và danh sách sản phẩm khi tra cứu ẩn danh không kèm SĐT xác thực.
        var recipientDisplay = hasPhoneParam ? shipment.RecipientName : MaskRecipientName(shipment.RecipientName);
        var items = hasPhoneParam
            ? shipment.Order.Items.Select(i => new ShipmentTrackItemDto(i.ProductNameSnapshot, i.SkuSnapshot, i.Quantity)).ToList()
            : [];

        return new ShipmentTrackResponseDto(
            shipment.ShipmentId,
            shipment.TrackingNumber,
            shipment.CarrierName,
            shipment.ShippingStatus,
            shipment.Order.OrderCode,
            shipment.Order.Status,
            recipientDisplay,
            OrderStateMachine.FormatIsoUtc(shipment.EstimatedDelivery),
            OrderStateMachine.FormatIsoUtc(shipment.ShippedAt),
            OrderStateMachine.FormatIsoUtc(shipment.DeliveredAt),
            items,
            timeline);
    }

    private static string MaskRecipientName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return "***";
        var trimmed = name.Trim();
        return trimmed.Length <= 2 ? "***" : string.Concat(trimmed.AsSpan(0, 1), "***", trimmed.AsSpan(trimmed.Length - 1));
    }

    public async Task<PageResponse<AdminShipmentItemResponseDto>> GetAdminShipmentsAsync(
        int page, int size, string? carrier, string? status, string? search, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Shipments
            .AsNoTracking()
            .Include(s => s.Order)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(carrier) && !carrier.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var c = carrier.Trim().ToUpperInvariant();
            query = query.Where(s => s.CarrierName.ToUpper() == c);
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(s => s.ShippingStatus == st);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(s =>
                s.TrackingNumber.ToLower().Contains(kw)
                || s.Order.OrderCode.ToLower().Contains(kw)
                || (s.RecipientName != null && s.RecipientName.ToLower().Contains(kw)));
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(s => s.CreatedAt)
            .ThenByDescending(s => s.ShipmentId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var orderIds = rows.Select(s => s.OrderId).Distinct().ToList();
        var imeiByOrder = _imeiManager is not null && orderIds.Count > 0
            ? await _imeiManager.GetOrderImeisBatchAsync(orderIds, ct)
            : new Dictionary<long, List<string>>();

        var items = rows.Select(s => new AdminShipmentItemResponseDto(
            s.ShipmentId,
            s.OrderId,
            s.Order.OrderCode,
            s.TrackingNumber,
            s.CarrierName,
            s.ShippingStatus,
            s.Order.Status,
            s.RecipientName,
            s.RecipientPhone,
            s.ShippingAddress,
            s.CodAmount,
            OrderStateMachine.FormatIsoUtc(s.EstimatedDelivery),
            OrderStateMachine.FormatIsoUtc(s.ShippedAt),
            OrderStateMachine.FormatIsoUtc(s.DeliveredAt),
            s.FailReason,
            OrderStateMachine.FormatIsoUtc(s.CreatedAt),
            imeiByOrder.TryGetValue(s.OrderId, out var codes) && codes.Count > 0 ? codes : null)).ToList();

        return PageResponse<AdminShipmentItemResponseDto>.Of(items, safePage, safeSize, total);
    }

    public async Task<Dictionary<string, long>> GetAdminShipmentSummaryAsync(CancellationToken ct) =>
        await _db.Shipments
            .AsNoTracking()
            .GroupBy(s => s.ShippingStatus)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

    public async Task<ShipmentStatusSyncResponseDto> UpdateShipmentStatusAsync(
        long staffUserId, long shipmentId, ShipmentStatusUpdateRequest request, CancellationToken ct)
    {
        var shipment = await _db.Shipments
            .Include(s => s.Order)
                .ThenInclude(o => o.Items)
                    .ThenInclude(i => i.Variant)
                        .ThenInclude(v => v.Product)
            .FirstOrDefaultAsync(s => s.ShipmentId == shipmentId, ct)
            ?? throw AppException.NotFound($"Không tìm thấy vận đơn ID {shipmentId}!", "ERR_SHIPMENT_NOT_FOUND");

        var nextStatus = request.Status!.Trim().ToUpperInvariant();
        if (!OrderStateMachine.CanTransitionShipment(shipment.ShippingStatus, nextStatus))
        {
            throw AppException.BadRequest(
                $"Không thể chuyển trạng thái vận đơn từ {shipment.ShippingStatus} sang {nextStatus}.",
                "ERR_SHIPMENT_INVALID_STATE");
        }

        var now = DateTime.UtcNow;
        var order = shipment.Order;
        shipment.ShippingStatus = nextStatus;
        shipment.UpdatedByUserId = staffUserId;
        shipment.Notes = request.Note?.Trim() ?? shipment.Notes;
        shipment.UpdatedAt = now;
        shipment.Version++;

        switch (nextStatus)
        {
            case "PICKED":
                shipment.ShippedAt = now;
                await _stockReservation.ExportStockForOrderAsync(order.OrderId, staffUserId, "Xuất kho MB03 khi lấy hàng", ct);
                OrderStateMachine.TransitionOrder(_db, order, "PICKED_UP", staffUserId, request.Note ?? "Đơn vị vận chuyển đã lấy hàng", now);
                break;

            case "IN_TRANSIT":
                shipment.ShippedAt ??= now;
                OrderStateMachine.TransitionOrder(_db, order, "SHIPPING", staffUserId, request.Note ?? "Đơn hàng đang trên đường giao", now);
                break;

            case "DELIVERED":
                shipment.DeliveredAt = now;
                order.CompletedAt = now;
                if (order.PaymentMethod == "COD" && (request.CodCollected ?? true))
                {
                    order.PaymentStatus = "PAID";
                }
                foreach (var item in order.Items)
                {
                    item.Variant.Product.SoldCount += item.Quantity;
                }
                OrderStateMachine.TransitionOrder(_db, order, "COMPLETED", staffUserId, request.Note ?? "Giao hàng thành công", now);
                if (_imeiManager is not null)
                {
                    await _imeiManager.ActivateWarrantyForOrderAsync(order.OrderId, now, ct);
                }
                break;

            case "FAILED_DELIVERY":
                shipment.FailReason = request.Note?.Trim() ?? "Giao hàng thất bại";
                OrderStateMachine.TransitionOrder(_db, order, "RETURNING", staffUserId, shipment.FailReason, now);
                break;

            case "CANCELLED":
                await _stockReservation.ReleaseStockForOrderAsync(order.OrderId, request.Note ?? "Hủy vận đơn", ct);
                if (_imeiManager is not null)
                {
                    await _imeiManager.ReleaseImeisForOrderAsync(order.OrderId, staffUserId, request.Note ?? "Hủy vận đơn", ct);
                }
                OrderStateMachine.TransitionOrder(_db, order, "CANCELLED", staffUserId, request.Note ?? "Hủy vận đơn", now);
                break;
        }

        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyUserOrderUpdatedAsync(
                order.UserId, order.OrderId, order.OrderCode, order.Status, order.PaymentStatus, ct);
            if (nextStatus is "DELIVERED" or "CANCELLED")
            {
                await _storefrontRealtime.NotifyCatalogUpdatedAsync("PRODUCTS", nextStatus, order.OrderId, ct);
            }
        }
        _adminRealtime?.Publish("SHIPMENTS", nextStatus, shipment.TrackingNumber, $"Vận đơn {shipment.TrackingNumber} -> {nextStatus}.");

        return new ShipmentStatusSyncResponseDto(
            shipment.ShipmentId,
            shipment.TrackingNumber,
            shipment.ShippingStatus,
            order.OrderId,
            order.OrderCode,
            order.Status,
            order.PaymentStatus,
            OrderStateMachine.FormatIsoUtc(now));
    }

    public async Task<ShipmentFailDeliveryResponseDto> FailDeliveryAsync(
        long staffUserId, long shipmentId, ShipmentFailDeliveryRequest request, CancellationToken ct)
    {
        var shipment = await _db.Shipments
            .Include(s => s.Order)
            .FirstOrDefaultAsync(s => s.ShipmentId == shipmentId, ct)
            ?? throw AppException.NotFound($"Không tìm thấy vận đơn ID {shipmentId}!", "ERR_SHIPMENT_NOT_FOUND");

        if (!OrderStateMachine.CanTransitionShipment(shipment.ShippingStatus, "FAILED_DELIVERY"))
        {
            throw AppException.BadRequest(
                $"Vận đơn đang ở trạng thái {shipment.ShippingStatus}, không thể đánh dấu giao thất bại.",
                "ERR_SHIPMENT_INVALID_STATE");
        }

        var now = DateTime.UtcNow;
        shipment.ShippingStatus = "FAILED_DELIVERY";
        shipment.FailReason = request.FailReason!.Trim();
        shipment.Notes = request.Note?.Trim();
        shipment.UpdatedByUserId = staffUserId;
        shipment.UpdatedAt = now;
        shipment.Version++;

        OrderStateMachine.TransitionOrder(
            _db, shipment.Order, "RETURNING", staffUserId, $"Giao thất bại: {shipment.FailReason}", now);

        await _db.SaveChangesAsync(ct);

        return new ShipmentFailDeliveryResponseDto(
            shipment.ShipmentId,
            shipment.TrackingNumber,
            shipment.ShippingStatus,
            shipment.OrderId,
            shipment.Order.OrderCode,
            shipment.Order.Status,
            shipment.FailReason,
            OrderStateMachine.FormatIsoUtc(now));
    }
}
