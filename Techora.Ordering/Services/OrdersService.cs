using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using System.Globalization;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Techora.Ordering.Data;
using Techora.Ordering.Entities;
using Techora.Commerce.DTOs;
using Techora.Commerce.Services;
using Techora.Ordering.DTOs;
using Techora.Shared.Caching;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Ordering.Services;

public interface IOrdersService
{
    Task<CreateOrderResponseDto> CreateOrderAsync(
        long userId, CreateOrderRequest request, string? idempotencyKey, CancellationToken ct);
    Task<PageResponse<MyOrderItemResponseDto>> GetMyOrdersAsync(
        long userId, int page, int size, string? status, CancellationToken ct);
    Task<OrderDetailResponseDto> GetOrderDetailAsync(
        long requesterUserId, bool isStaffOrAdmin, string orderCode, CancellationToken ct);
    Task<CancelOrderResponseDto> CancelOrderAsync(
        long requesterUserId, bool isStaffOrAdmin, string orderCode, CancelOrderRequest request, CancellationToken ct);
    Task<OrderDetailResponseDto> CustomerNotifyPaymentAsync(
        long userId, long orderId, string? note, CancellationToken ct);
    Task<AdminOrderListResponseDto> GetAdminOrdersAsync(
        int page, int size, string? status, string? paymentStatus, string? search, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct);
    Task<ConfirmOrderResponseDto> ConfirmOrderAsync(
        long staffUserId, long orderId, ConfirmOrderRequest request, CancellationToken ct);
    Task<OrderDetailResponseDto> PrepareOrderAsync(long staffUserId, long orderId, CancellationToken ct);
    Task<OrderDetailResponseDto> PrepareOrderAsync(long staffUserId, long orderId, PrepareOrderRequest? request, CancellationToken ct);
    Task<List<OrderItemImeiRequirementDto>> GetOrderImeiRequirementsAsync(long orderId, CancellationToken ct);
    Task<PackExportOrderResponseDto> PackAndExportOrderAsync(
        long staffUserId, long orderId, PackExportOrderRequest request, CancellationToken ct);
    Task<OrderDetailResponseDto> ConfirmOrderPaymentAsync(
        long staffUserId, long orderId, string? note, CancellationToken ct);
    Task<OrderDetailResponseDto> ResolveOrderRefundAsync(
        long staffUserId, long orderId, ResolveRefundRequest request, CancellationToken ct);
    Task<OrderDetailResponseDto> ReceiveReturnOrderAsync(
        long staffUserId, long orderId, string? note, string condition, CancellationToken ct);
}

public sealed class OrdersService : IOrdersService
{
    private const int DefaultReservationMinutes = 30;
    private static readonly TimeSpan IdempotencyLockTtl = TimeSpan.FromSeconds(30);
    private readonly IOrderingDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IVoucherService _voucherService;
    private readonly ICacheStore _cache;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;
    private readonly IImeiManager? _imeiManager;

    public OrdersService(
        IOrderingDbContext db,
        IStockReservationService stockReservation,
        IVoucherService voucherService,
        ICacheStore cache,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null,
        IImeiManager? imeiManager = null)
    {
        _db = db;
        _stockReservation = stockReservation;
        _voucherService = voucherService;
        _cache = cache;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
        _imeiManager = imeiManager;
    }

    public async Task<CreateOrderResponseDto> CreateOrderAsync(
        long userId, CreateOrderRequest request, string? idempotencyKey, CancellationToken ct)
    {
        var normalizedKey = string.IsNullOrWhiteSpace(idempotencyKey) ? null : idempotencyKey.Trim();
        if (normalizedKey is null)
        {
            return await CreateOrderCoreAsync(userId, request, null, ct);
        }

        // Fast-path check for already-committed order before acquiring distributed lock.
        var existingFast = await _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == normalizedKey, ct);
        if (existingFast is not null)
        {
            return BuildCreateOrderResponse(existingFast, existingFast.Items.Count);
        }

        var lockKey = $"idem:order:{userId}:{normalizedKey}";
        var lockToken = Guid.NewGuid().ToString("N");
        var acquired = await _cache.TryAcquireLockAsync(lockKey, lockToken, IdempotencyLockTtl, ct);
        if (!acquired)
        {
            throw AppException.Conflict(
                "Yêu cầu đặt hàng với khóa này đang được xử lý, vui lòng không gửi trùng lặp.",
                "ERR_IDEMPOTENCY_IN_PROGRESS");
        }

        try
        {
            // Re-check inside lock to handle requests that raced right as the previous one committed.
            var existingInside = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.UserId == userId && o.IdempotencyKey == normalizedKey, ct);
            if (existingInside is not null)
            {
                return BuildCreateOrderResponse(existingInside, existingInside.Items.Count);
            }

            return await CreateOrderCoreAsync(userId, request, normalizedKey, ct);
        }
        finally
        {
            await _cache.ReleaseLockAsync(lockKey, lockToken, CancellationToken.None);
        }
    }

    private async Task<CreateOrderResponseDto> CreateOrderCoreAsync(
        long userId, CreateOrderRequest request, string? normalizedKey, CancellationToken ct)
    {

        var reqItems = request.Items ?? [];
        if (reqItems.Count == 0)
        {
            throw AppException.BadRequest("Danh sách sản phẩm không được để trống", "INVALID_REQUEST");
        }

        // Gộp các variant bị trùng trong request thành một dòng.
        var groupedItems = reqItems
            .GroupBy(i => i.VariantId!.Value)
            .Select(g => new StockOrderItem(g.Key, g.Sum(x => x.Quantity!.Value)))
            .ToList();

        var variantIds = groupedItems.Select(x => x.VariantId).ToList();
        var variants = await _db.ProductVariants
            .Include(v => v.Product)
            .Where(v => variantIds.Contains(v.VariantId))
            .ToDictionaryAsync(v => v.VariantId, ct);

        foreach (var item in groupedItems)
        {
            if (!variants.TryGetValue(item.VariantId, out var variant))
            {
                throw AppException.NotFound($"Không tìm thấy biến thể sản phẩm ID {item.VariantId}", "VARIANT_NOT_FOUND");
            }
            if (!variant.IsActive || !string.Equals(variant.Product.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
            {
                throw AppException.BadRequest($"Sản phẩm '{variant.Product.Name}' hiện đã ngừng kinh doanh.", "PRODUCT_INACTIVE");
            }
        }

        var now = DateTime.UtcNow;
        var activePromoMap = await _db.PromotionVariants
            .AsNoTracking()
            .Include(pv => pv.Promotion)
            .Where(pv => variantIds.Contains(pv.VariantId)
                && pv.Promotion.IsActive
                && pv.Promotion.Status != "PAUSED"
                && pv.Promotion.Status != "ENDED"
                && (pv.Promotion.StartDate == null || pv.Promotion.StartDate <= now)
                && (pv.Promotion.EndDate == null || pv.Promotion.EndDate >= now))
            .OrderBy(pv => pv.PromotionalPrice)
            .ToListAsync(ct);

        var promoPrices = new Dictionary<long, decimal>();
        foreach (var pv in activePromoMap)
        {
            promoPrices.TryAdd(pv.VariantId, pv.PromotionalPrice);
        }

        var productIds = variants.Values.Select(v => v.ProductId).Distinct().ToList();
        var primaryImages = await _db.ProductImages
            .AsNoTracking()
            .Where(img => productIds.Contains(img.ProductId) && img.IsPrimary)
            .GroupBy(img => img.ProductId)
            .Select(g => new { ProductId = g.Key, Url = g.OrderBy(x => x.SortOrder).Select(x => x.ImageUrl).FirstOrDefault() })
            .ToDictionaryAsync(x => x.ProductId, x => x.Url, ct);

        var subtotal = 0m;
        var orderItems = new List<OrderItemEntity>(groupedItems.Count);
        foreach (var reqItem in groupedItems)
        {
            var variant = variants[reqItem.VariantId];
            var basePrice = variant.SalePrice > 0 ? variant.SalePrice : variant.ListPrice;
            var unitPrice = promoPrices.TryGetValue(variant.VariantId, out var pp) && pp > 0 ? pp : basePrice;
            var lineTotal = unitPrice * reqItem.Quantity;
            subtotal += lineTotal;

            var imageUrl = !string.IsNullOrWhiteSpace(variant.ImageUrl)
                ? variant.ImageUrl
                : primaryImages.GetValueOrDefault(variant.ProductId);

            orderItems.Add(new OrderItemEntity
            {
                VariantId = variant.VariantId,
                SkuSnapshot = variant.Sku,
                ProductNameSnapshot = variant.Product.Name,
                ColorSnapshot = variant.Color,
                RomSnapshot = variant.RomGb.HasValue ? $"{variant.RomGb}GB" : null,
                ImageUrl = imageUrl,
                Price = unitPrice,
                Quantity = reqItem.Quantity,
                TotalPrice = lineTotal,
                CreatedAt = now
            });
        }

        // Kiểm tra và áp dụng voucher nếu khách có nhập.
        long? voucherId = null;
        var voucherDiscount = 0m;
        if (!string.IsNullOrWhiteSpace(request.VoucherCode))
        {
            var applied = await _voucherService.ApplyVoucherAsync(
                new ApplyVoucherRequest(request.VoucherCode.Trim(), subtotal), ct);
            voucherId = applied.VoucherId;
            voucherDiscount = applied.DiscountAmount;
        }

        // Phí vận chuyển luôn tính phía server theo phương thức giao hàng, bỏ qua giá trị client gửi.
        var shippingFee = string.Equals(request.ShippingMethod, "express", StringComparison.OrdinalIgnoreCase)
            ? 50000m
            : 0m;
        var finalAmount = Math.Max(0m, subtotal - voucherDiscount + shippingFee);

        var paymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod)
            ? "COD"
            : request.PaymentMethod.Trim().ToUpperInvariant();
        var isCod = paymentMethod == "COD";

        var orderCode = $"ORD-{now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(100000, 999999)}";
        var order = new OrderEntity
        {
            UserId = userId,
            VoucherId = voucherId,
            OrderCode = orderCode,
            IdempotencyKey = normalizedKey,
            TotalAmount = subtotal,
            DiscountAmount = voucherDiscount,
            ShippingFee = shippingFee,
            FinalAmount = finalAmount,
            Status = isCod ? "WAITING_CONFIRMATION" : "PENDING_PAYMENT",
            PaymentMethod = paymentMethod,
            PaymentStatus = isCod ? "UNPAID" : "PENDING",
            ShippingAddress = request.ShippingAddress!.Trim(),
            RecipientName = request.RecipientName!.Trim(),
            RecipientPhone = request.RecipientPhone!.Trim(),
            Note = request.Note?.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        };

        var isRelational = _db.Database.IsRelational();
        await using var tx = isRelational ? await _db.Database.BeginTransactionAsync(ct) : null;

        _db.Orders.Add(order);
        await _db.SaveChangesAsync(ct);

        var reserved = await _stockReservation.ReserveStockForOrderAsync(
            order.OrderId, groupedItems, DefaultReservationMinutes, ct);
        if (!reserved)
        {
            if (tx is not null)
            {
                await tx.RollbackAsync(ct);
            }
            else
            {
                _db.Orders.Remove(order);
                await _db.SaveChangesAsync(ct);
            }

            throw AppException.BadRequest(
                "Một hoặc nhiều sản phẩm trong đơn hàng không đủ tồn kho khả dụng!",
                "INSUFFICIENT_STOCK");
        }

        if (voucherId.HasValue)
        {
            var incremented = await _voucherService.TryIncrementUsageAsync(voucherId.Value, now, ct);
            if (!incremented)
            {
                if (tx is not null)
                {
                    await tx.RollbackAsync(ct);
                }
                else
                {
                    await _stockReservation.ReleaseStockForOrderAsync(order.OrderId, "Voucher hết lượt sử dụng", ct);
                    _db.Orders.Remove(order);
                    await _db.SaveChangesAsync(ct);
                }

                throw AppException.BadRequest(
                    "Mã giảm giá đã hết lượt sử dụng hoặc hết hiệu lực!",
                    "ERR_VOUCHER_LIMIT_REACHED");
            }
        }

        foreach (var oi in orderItems)
        {
            oi.OrderId = order.OrderId;
            _db.OrderItems.Add(oi);
        }

        _db.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.OrderId,
            ChangedByUserId = userId,
            PreviousStatus = null,
            NewStatus = order.Status,
            Note = "Khách hàng khởi tạo đơn hàng",
            CreatedAt = now
        });

        OrderStateMachine.EnqueueOrderNotification(_db, order, order.Status, null, now);

        OrderStateMachine.EnqueueOutbox(
            _db,
            "Order",
            order.OrderId.ToString(CultureInfo.InvariantCulture),
            "ORDER_CREATED",
            "techora.orders.events",
            new { order.OrderId, order.OrderCode, order.UserId, order.FinalAmount, order.PaymentMethod },
            now);

        // Xóa các sản phẩm đã đặt khỏi giỏ hàng nếu đặt từ luồng giỏ hàng thường.
        if (!request.BuyNow)
        {
            var cart = await _db.Carts.FirstOrDefaultAsync(c => c.UserId == userId, ct);
            if (cart is not null)
            {
                var cartItems = await _db.CartItems
                    .Where(ci => ci.CartId == cart.CartId && variantIds.Contains(ci.VariantId))
                    .ToListAsync(ct);
                if (cartItems.Count > 0)
                {
                    _db.CartItems.RemoveRange(cartItems);
                    cart.UpdatedAt = now;
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        await NotifyOrderRealtimeAsync(order, "CREATED", "INVENTORY", ct);
        return BuildCreateOrderResponse(order, orderItems.Count);
    }

    public async Task<PageResponse<MyOrderItemResponseDto>> GetMyOrdersAsync(
        long userId, int page, int size, string? status, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 5 : size;

        var query = _db.Orders
            .AsNoTracking()
            .Include(o => o.Items)
                .ThenInclude(i => i.Variant)
            .Where(o => o.UserId == userId);

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(o => o.Status == st);
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.OrderId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var orderIds = rows.Select(o => o.OrderId).ToList();
        var historiesByOrderId = orderIds.Count == 0
            ? new Dictionary<long, List<OrderStatusHistoryResponseDto>>()
            : (await _db.OrderStatusHistories
                .AsNoTracking()
                .Where(h => orderIds.Contains(h.OrderId))
                .Include(h => h.ChangedBy)
                .OrderByDescending(h => h.CreatedAt)
                .ThenByDescending(h => h.HistoryId)
                .ToListAsync(ct))
                .GroupBy(h => h.OrderId)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(h => new OrderStatusHistoryResponseDto(
                        h.HistoryId,
                        h.PreviousStatus,
                        h.NewStatus,
                        h.Note,
                        h.ChangedBy is not null ? $"{h.ChangedBy.FullName} ({h.ChangedBy.Role})" : "Hệ thống",
                        OrderStateMachine.FormatIsoUtc(h.CreatedAt))).ToList());

        var itemImeis = (_imeiManager is not null && orderIds.Count > 0)
            ? await _imeiManager.GetOrderItemImeisByOrderIdsAsync(orderIds, ct)
            : new Dictionary<long, List<string>>();

        var items = rows.Select(o =>
        {
            var first = o.Items.FirstOrDefault();
            var orderItems = o.Items.Select(i => new OrderItemResponseDto(
                i.OrderItemId,
                i.VariantId,
                i.Variant?.ProductId ?? 0,
                i.ProductNameSnapshot,
                i.SkuSnapshot,
                i.ColorSnapshot,
                i.RomSnapshot,
                i.ImageUrl,
                i.Price,
                i.Quantity,
                i.TotalPrice,
                itemImeis.TryGetValue(i.OrderItemId, out var imeiCodes) && imeiCodes.Count > 0 ? imeiCodes : null)).ToList();

            historiesByOrderId.TryGetValue(o.OrderId, out var history);

            return new MyOrderItemResponseDto(
                o.OrderId,
                o.OrderCode,
                o.Status,
                o.PaymentMethod,
                o.PaymentStatus,
                o.FinalAmount,
                o.Items.Sum(i => i.Quantity),
                first?.ProductNameSnapshot,
                first?.ImageUrl,
                OrderStateMachine.FormatIsoUtc(o.CreatedAt),
                o.RecipientName,
                o.RecipientPhone,
                o.ShippingAddress,
                OrderStateMachine.FormatIsoUtc(o.UpdatedAt),
                OrderStateMachine.FormatIsoUtc(o.CompletedAt),
                orderItems,
                history ?? []);
        }).ToList();

        return PageResponse<MyOrderItemResponseDto>.Of(items, safePage, safeSize, total);
    }

    public async Task<OrderDetailResponseDto> GetOrderDetailAsync(
        long requesterUserId, bool isStaffOrAdmin, string orderCode, CancellationToken ct)
    {
        var order = await FindOrderByCodeOrIdAsync(orderCode, ct);
        if (!isStaffOrAdmin && order.UserId != requesterUserId)
        {
            throw AppException.Forbidden("Bạn không có quyền xem đơn hàng này.");
        }
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    public async Task<CancelOrderResponseDto> CancelOrderAsync(
        long requesterUserId, bool isStaffOrAdmin, string orderCode, CancelOrderRequest request, CancellationToken ct)
    {
        var order = await FindOrderByCodeOrIdAsync(orderCode, ct);
        if (!isStaffOrAdmin && order.UserId != requesterUserId)
        {
            throw AppException.Forbidden("Bạn không có quyền hủy đơn hàng này.");
        }

        if (order.Status is not ("PENDING" or "PENDING_PAYMENT" or "WAITING_CONFIRMATION" or "CONFIRMED" or "PREPARING"))
        {
            throw AppException.BadRequest(
                $"Không thể hủy đơn hàng đang ở trạng thái {order.Status}.",
                "ERR_ORDER_CANNOT_CANCEL");
        }

        var now = DateTime.UtcNow;
        var reason = request.Reason!.Trim();
        order.CancelReason = reason;

        if (order.PaymentStatus is "PAID" or "CUSTOMER_CONFIRMED")
        {
            order.PaymentStatus = "REFUND_PENDING";
            if (request.BankInfo is not null)
            {
                order.RefundBankName = request.BankInfo.BankName?.Trim();
                order.RefundAccountNumber = request.BankInfo.BankAccountNumber?.Trim();
                order.RefundAccountHolder = request.BankInfo.BankAccountHolder?.Trim();
            }
        }
        else
        {
            order.PaymentStatus = "CANCELLED";
        }

        // Hủy vận đơn đang chờ lấy hàng (READY_TO_PICK) gắn với đơn này nếu có.
        var openShipments = await _db.Shipments
            .Where(s => s.OrderId == order.OrderId && s.ShippingStatus == "READY_TO_PICK")
            .ToListAsync(ct);
        foreach (var sh in openShipments)
        {
            sh.ShippingStatus = "CANCELLED";
            sh.Notes = reason;
            sh.UpdatedAt = now;
        }

        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;

        // Chuyển trạng thái và kiểm tra Version trước khi nhả kho để tránh race condition với luồng thanh toán.
        OrderStateMachine.TransitionOrder(_db, order, "CANCELLED", requesterUserId, reason, now);
        await _db.SaveChangesAsync(ct);

        var stockReleased = await _stockReservation.ReleaseStockForOrderAsync(order.OrderId, reason, ct);
        if (_imeiManager is not null)
        {
            await _imeiManager.ReleaseImeisForOrderAsync(order.OrderId, requesterUserId, reason, ct);
        }
        if (order.VoucherId.HasValue)
        {
            await _voucherService.DecrementUsageIfPossibleAsync(order.VoucherId.Value, now, ct);
        }

        OrderStateMachine.EnqueueOutbox(
            _db,
            "Order",
            order.OrderId.ToString(CultureInfo.InvariantCulture),
            "ORDER_CANCELLED",
            "techora.orders.events",
            new { order.OrderId, order.OrderCode, Reason = reason, StockReleased = stockReleased },
            now);

        await _db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }

        await NotifyOrderRealtimeAsync(order, "CANCELLED", "INVENTORY", ct);
        return new CancelOrderResponseDto(
            order.OrderId,
            order.OrderCode,
            order.Status,
            order.PaymentStatus,
            reason,
            stockReleased,
            OrderStateMachine.FormatIsoUtc(now));
    }

    public async Task<OrderDetailResponseDto> CustomerNotifyPaymentAsync(
        long userId, long orderId, string? note, CancellationToken ct)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.UserId != userId)
        {
            throw AppException.Forbidden("Bạn không có quyền cập nhật đơn hàng này.");
        }

        if (order.Status != "PENDING_PAYMENT")
        {
            throw AppException.BadRequest("Đơn hàng không ở trạng thái chờ thanh toán.", "ERR_ORDER_INVALID_STATE");
        }

        var now = DateTime.UtcNow;
        order.PaymentStatus = "CUSTOMER_CONFIRMED";
        order.UpdatedAt = now;
        _db.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.OrderId,
            ChangedByUserId = userId,
            PreviousStatus = order.Status,
            NewStatus = order.Status,
            Note = string.IsNullOrWhiteSpace(note) ? "Khách hàng thông báo đã chuyển khoản" : note.Trim(),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    public async Task<AdminOrderListResponseDto> GetAdminOrdersAsync(
        int page, int size, string? status, string? paymentStatus, string? search, DateOnly? fromDate, DateOnly? toDate, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 10 : size;

        var query = _db.Orders
            .AsNoTracking()
            .AsSplitQuery()
            .Include(o => o.Items)
            .Include(o => o.Shipments)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(o => o.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(paymentStatus) && !paymentStatus.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var ps = paymentStatus.Trim().ToUpperInvariant();
            query = query.Where(o => o.PaymentStatus == ps);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLowerInvariant();
            query = query.Where(o =>
                o.OrderCode.ToLower().Contains(kw)
                || o.RecipientName.ToLower().Contains(kw)
                || o.RecipientPhone.Contains(kw));
        }

        if (fromDate.HasValue)
        {
            var start = fromDate.Value.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAt >= start);
        }

        if (toDate.HasValue)
        {
            var end = toDate.Value.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc);
            query = query.Where(o => o.CreatedAt <= end);
        }

        var total = await query.LongCountAsync(ct);
        var rows = await query
            .OrderByDescending(o => o.CreatedAt)
            .ThenByDescending(o => o.OrderId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var statusCounts = await _db.Orders
            .AsNoTracking()
            .GroupBy(o => o.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var content = rows.Select(o =>
        {
            var ship = o.Shipments.OrderByDescending(s => s.ShipmentId).FirstOrDefault();
            return new AdminOrderItemResponseDto(
                o.OrderId,
                o.OrderCode,
                o.RecipientName,
                o.RecipientPhone,
                o.Status,
                o.PaymentMethod,
                o.PaymentStatus,
                o.FinalAmount,
                o.Items.Sum(i => i.Quantity),
                ship?.CarrierName,
                ship?.TrackingNumber,
                OrderStateMachine.FormatIsoUtc(o.CreatedAt));
        }).ToList();

        var totalPages = (int)Math.Ceiling(total / (double)safeSize);
        return new AdminOrderListResponseDto
        {
            Content = content,
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            StatusCounts = statusCounts
        };
    }

    public async Task<ConfirmOrderResponseDto> ConfirmOrderAsync(
        long staffUserId, long orderId, ConfirmOrderRequest request, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        var now = DateTime.UtcNow;
        OrderStateMachine.TransitionOrder(_db, order, "CONFIRMED", staffUserId, request.Note ?? "Nhân viên duyệt xác nhận đơn hàng", now);

        var carrier = request.Carrier!.Trim().ToUpperInvariant();
        var shipment = order.Shipments.OrderByDescending(s => s.ShipmentId).FirstOrDefault();
        if (shipment is null)
        {
            var tracking = $"{carrier}-{now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(100000, 999999)}";
            shipment = new ShipmentEntity
            {
                OrderId = order.OrderId,
                UpdatedByUserId = staffUserId,
                CarrierName = carrier,
                TrackingNumber = tracking,
                ShippingStatus = "READY_TO_PICK",
                EstimatedDelivery = now.AddDays(3),
                RecipientName = order.RecipientName,
                RecipientPhone = order.RecipientPhone,
                ShippingAddress = order.ShippingAddress,
                CodAmount = order.PaymentMethod == "COD" && order.PaymentStatus != "PAID" ? order.FinalAmount : 0m,
                Notes = request.Note?.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.Shipments.Add(shipment);
        }

        await _db.SaveChangesAsync(ct);
        await NotifyOrderRealtimeAsync(order, "CONFIRMED", null, ct);

        return new ConfirmOrderResponseDto(
            order.OrderId,
            order.OrderCode,
            order.Status,
            shipment.ShipmentId,
            shipment.CarrierName,
            shipment.TrackingNumber,
            OrderStateMachine.FormatIsoUtc(now));
    }

    public Task<OrderDetailResponseDto> PrepareOrderAsync(long staffUserId, long orderId, CancellationToken ct) =>
        PrepareOrderAsync(staffUserId, orderId, null, ct);

    public async Task<OrderDetailResponseDto> PrepareOrderAsync(
        long staffUserId, long orderId, PrepareOrderRequest? request, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        var now = DateTime.UtcNow;
        OrderStateMachine.TransitionOrder(
            _db,
            order,
            "PREPARING",
            staffUserId,
            string.IsNullOrWhiteSpace(request?.Note) ? "Đang chuẩn bị đóng gói hàng" : request.Note.Trim(),
            now);

        if (request?.ItemImeis is { Count: > 0 } && _imeiManager is not null)
        {
            var orderItems = await _db.OrderItems
                .AsNoTracking()
                .Where(i => i.OrderId == order.OrderId)
                .ToListAsync(ct);

            var imeiMap = request.ItemImeis
                .GroupBy(x => x.VariantId)
                .ToDictionary(g => g.Key, g => g.SelectMany(x => x.ImeiCodes ?? []).ToList());

            var assignments = orderItems.Select(oi => new OrderImeiAssignment(
                oi.OrderItemId,
                oi.VariantId,
                oi.Quantity,
                imeiMap.TryGetValue(oi.VariantId, out var codes) ? codes : null)).ToList();

            await _imeiManager.AssignImeisForOrderAsync(order.OrderId, assignments, staffUserId, ct);
        }

        if (order.Shipments.Count == 0)
        {
            _db.Shipments.Add(new ShipmentEntity
            {
                OrderId = order.OrderId,
                UpdatedByUserId = staffUserId,
                CarrierName = "GHN",
                TrackingNumber = $"GHN-{now:yyyyMMdd}-{RandomNumberGenerator.GetInt32(100000, 999999)}",
                ShippingStatus = "READY_TO_PICK",
                EstimatedDelivery = now.AddDays(3),
                RecipientName = order.RecipientName,
                RecipientPhone = order.RecipientPhone,
                ShippingAddress = order.ShippingAddress,
                CodAmount = order.PaymentMethod == "COD" && order.PaymentStatus != "PAID" ? order.FinalAmount : 0m,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        await NotifyOrderRealtimeAsync(order, "PREPARING", null, ct);
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    public async Task<List<OrderItemImeiRequirementDto>> GetOrderImeiRequirementsAsync(long orderId, CancellationToken ct)
    {
        var items = await _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .Where(i => i.OrderId == orderId)
            .ToListAsync(ct);

        if (items.Count == 0) return [];

        var variantIds = items.Select(i => i.VariantId).Distinct().ToList();
        var availableMap = _imeiManager is not null
            ? await _imeiManager.GetAvailableImeisByVariantsAsync(variantIds, 500, ct)
            : new Dictionary<long, List<string>>();
        var assignedMap = _imeiManager is not null
            ? await _imeiManager.GetOrderItemImeisAsync(orderId, ct)
            : new Dictionary<long, List<string>>();

        return items.Select(i => new OrderItemImeiRequirementDto(
            i.OrderItemId,
            i.VariantId,
            i.ProductNameSnapshot,
            i.SkuSnapshot,
            i.Quantity,
            i.Variant.Product.TrackImei,
            assignedMap.TryGetValue(i.OrderItemId, out var assigned) ? assigned : [],
            availableMap.TryGetValue(i.VariantId, out var avail) ? avail : [],
            i.Price,
            i.ColorSnapshot,
            i.RomSnapshot)).ToList();
    }

    public async Task<PackExportOrderResponseDto> PackAndExportOrderAsync(
        long staffUserId, long orderId, PackExportOrderRequest request, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Shipments)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.Status is not ("CONFIRMED" or "PREPARING"))
        {
            throw AppException.BadRequest(
                $"Chỉ có thể đóng gói & xuất kho đơn hàng ở trạng thái CONFIRMED hoặc PREPARING (hiện tại: {order.Status}).",
                "ERR_ORDER_INVALID_STATE");
        }

        var exportedItems = await _stockReservation.ExportStockForOrderAsync(
            order.OrderId, staffUserId, request.Note ?? $"Xuất kho MB03 cho đơn {order.OrderCode}", ct);

        if (_imeiManager is not null)
        {
            var orderItems = await _db.OrderItems
                .AsNoTracking()
                .Where(i => i.OrderId == order.OrderId)
                .ToListAsync(ct);

            var imeiMap = (request.ItemImeis ?? [])
                .GroupBy(x => x.VariantId)
                .ToDictionary(g => g.Key, g => g.SelectMany(x => x.ImeiCodes ?? []).ToList());

            var assignments = orderItems.Select(oi => new OrderImeiAssignment(
                oi.OrderItemId,
                oi.VariantId,
                oi.Quantity,
                imeiMap.TryGetValue(oi.VariantId, out var codes) ? codes : null)).ToList();

            await _imeiManager.AssignImeisForOrderAsync(order.OrderId, assignments, staffUserId, ct);
        }

        var now = DateTime.UtcNow;
        OrderStateMachine.TransitionOrder(_db, order, "PICKED_UP", staffUserId, request.Note ?? "Đã đóng gói & xuất kho MB03", now);

        var shipment = order.Shipments.OrderByDescending(s => s.ShipmentId).FirstOrDefault();
        if (shipment is not null && shipment.ShippingStatus == "READY_TO_PICK")
        {
            shipment.ShippingStatus = "PICKED";
            shipment.ShippedAt = now;
            shipment.UpdatedByUserId = staffUserId;
            shipment.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        await NotifyOrderRealtimeAsync(order, "PICKED_UP", "INVENTORY", ct);

        return new PackExportOrderResponseDto(
            order.OrderId,
            order.OrderCode,
            order.Status,
            shipment?.TrackingNumber,
            exportedItems,
            OrderStateMachine.FormatIsoUtc(now));
    }

    public async Task<OrderDetailResponseDto> ConfirmOrderPaymentAsync(
        long staffUserId, long orderId, string? note, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Payments)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        var now = DateTime.UtcNow;
        order.PaymentStatus = "PAID";
        order.UpdatedAt = now;

        if (order.Status == "PENDING_PAYMENT")
        {
            OrderStateMachine.TransitionOrder(
                _db, order, "WAITING_CONFIRMATION", staffUserId, note ?? "Xác nhận đã nhận tiền chuyển khoản", now);
        }

        var payment = order.Payments.OrderByDescending(p => p.PaymentId).FirstOrDefault();
        if (payment is not null)
        {
            payment.Status = "PAID";
            payment.PaidAt = now;
            payment.UpdatedAt = now;
        }
        else
        {
            _db.Payments.Add(new PaymentEntity
            {
                OrderId = order.OrderId,
                PaymentMethod = order.PaymentMethod,
                PaymentProvider = "BANK_TRANSFER",
                Amount = order.FinalAmount,
                TransactionRef = $"BANK-{order.OrderCode}-{RandomNumberGenerator.GetInt32(1000, 9999)}",
                Status = "PAID",
                PaidAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    public async Task<OrderDetailResponseDto> ResolveOrderRefundAsync(
        long staffUserId, long orderId, ResolveRefundRequest request, CancellationToken ct)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.PaymentStatus != "REFUND_PENDING")
        {
            throw AppException.BadRequest("Đơn hàng không ở trạng thái chờ hoàn tiền (REFUND_PENDING).", "ERR_ORDER_INVALID_STATE");
        }

        var now = DateTime.UtcNow;
        var approved = request.Approved ?? true;
        order.PaymentStatus = approved ? "REFUNDED" : "REFUND_REJECTED";
        order.RefundTransactionRef = approved
            ? (request.TransactionRef?.Trim() ?? $"REF-{order.OrderCode}-{RandomNumberGenerator.GetInt32(1000, 9999)}")
            : null;
        order.RefundedAt = approved ? now : null;
        order.UpdatedAt = now;

        _db.OrderStatusHistories.Add(new OrderStatusHistoryEntity
        {
            OrderId = order.OrderId,
            ChangedByUserId = staffUserId,
            PreviousStatus = order.Status,
            NewStatus = order.Status,
            Note = request.Note ?? (approved ? "Đã hoàn tiền thành công" : "Từ chối hoàn tiền"),
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    public async Task<OrderDetailResponseDto> ReceiveReturnOrderAsync(
        long staffUserId, long orderId, string? note, string condition, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderId == orderId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.Status != "RETURNING")
        {
            throw AppException.BadRequest("Đơn hàng không ở trạng thái đang hoàn về (RETURNING).", "ERR_ORDER_INVALID_STATE");
        }

        var now = DateTime.UtcNow;
        var isIntact = !string.Equals(condition, "DAMAGED", StringComparison.OrdinalIgnoreCase);

        await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;

        var invMap = await _db.Inventories
            .AsNoTracking()
            .Where(i => order.Items.Select(x => x.VariantId).Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, i => i.OnHandQty, ct);

        foreach (var item in order.Items)
        {
            var qtyBefore = invMap.GetValueOrDefault(item.VariantId, 0);
            if (isIntact)
            {
                var updatedBefore = await _stockReservation.RestockOnHandAsync(item.VariantId, item.Quantity, now, ct);
                if (updatedBefore.HasValue)
                {
                    qtyBefore = updatedBefore.Value;
                }
            }

            _db.InventoryTransactions.Add(new InventoryTransactionEntity
            {
                VariantId = item.VariantId,
                OrderId = order.OrderId,
                PerformedByUserId = staffUserId,
                TransactionType = "RETURN",
                FormCode = "MB04",
                Quantity = isIntact ? item.Quantity : 0,
                QtyBefore = qtyBefore,
                QtyAfter = isIntact ? qtyBefore + item.Quantity : qtyBefore,
                Reason = isIntact
                    ? $"Nhập hoàn kho theo biên bản MB04 (Nguyên vẹn): {note ?? "Giao hàng thất bại"}"
                    : $"[KHO KIỂM ĐỊNH / THANH LÝ] Hàng hoàn hư hại MB04: {note ?? "Hư hại ngoại quan"}",
                CreatedAt = now
            });
        }

        if (order.PaymentStatus == "PAID")
        {
            order.PaymentStatus = "REFUND_PENDING";
        }

        OrderStateMachine.TransitionOrder(_db, order, "CANCELLED", staffUserId, note ?? "Đã nhận hàng hoàn kho MB04", now);
        await _db.SaveChangesAsync(ct);
        if (tx is not null)
        {
            await tx.CommitAsync(ct);
        }
        await NotifyOrderRealtimeAsync(order, "RETURN_RECEIVED", "INVENTORY", ct);
        return await BuildOrderDetailDtoAsync(order, ct);
    }

    private async Task NotifyOrderRealtimeAsync(OrderEntity order, string action, string? extraCatalogDomain, CancellationToken ct)
    {
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyUserOrderUpdatedAsync(
                order.UserId, order.OrderId, order.OrderCode, order.Status, order.PaymentStatus, ct);
            if (!string.IsNullOrEmpty(extraCatalogDomain))
            {
                await _storefrontRealtime.NotifyCatalogUpdatedAsync(extraCatalogDomain, action, order.OrderId, ct);
            }
        }
        _adminRealtime?.Publish("ORDERS", action, order.OrderCode, $"Đơn hàng {order.OrderCode} vừa cập nhật ({order.Status}).");
    }

    private async Task<OrderEntity> FindOrderByCodeOrIdAsync(string orderCodeOrId, CancellationToken ct)
    {
        OrderEntity? order = null;
        if (long.TryParse(orderCodeOrId, out var id))
        {
            order = await _db.Orders.FirstOrDefaultAsync(o => o.OrderId == id, ct);
        }
        order ??= await _db.Orders.FirstOrDefaultAsync(o => o.OrderCode == orderCodeOrId, ct);
        return order ?? throw AppException.NotFound($"Không tìm thấy đơn hàng '{orderCodeOrId}'!", "ERR_ORDER_NOT_FOUND");
    }

    private async Task<OrderDetailResponseDto> BuildOrderDetailDtoAsync(OrderEntity order, CancellationToken ct)
    {
        var items = await _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Variant)
            .Where(i => i.OrderId == order.OrderId)
            .ToListAsync(ct);

        var history = await _db.OrderStatusHistories
            .AsNoTracking()
            .Include(h => h.ChangedBy)
            .Where(h => h.OrderId == order.OrderId)
            .OrderByDescending(h => h.CreatedAt)
            .ThenByDescending(h => h.HistoryId)
            .ToListAsync(ct);

        var shipment = await _db.Shipments
            .AsNoTracking()
            .Where(s => s.OrderId == order.OrderId)
            .OrderByDescending(s => s.ShipmentId)
            .FirstOrDefaultAsync(ct);

        var ret = await _db.ReturnRequests
            .AsNoTracking()
            .Where(r => r.OrderId == order.OrderId)
            .OrderByDescending(r => r.ReturnId)
            .FirstOrDefaultAsync(ct);

        string? deadline = null;
        long? remaining = null;
        if (order.Status == "PENDING_PAYMENT")
        {
            var exp = order.CreatedAt.AddMinutes(DefaultReservationMinutes);
            deadline = OrderStateMachine.FormatIsoUtc(exp);
            remaining = Math.Max(0, (long)(exp - DateTime.UtcNow).TotalSeconds);
        }

        var itemImeis = _imeiManager is not null
            ? await _imeiManager.GetOrderItemImeisAsync(order.OrderId, ct)
            : new Dictionary<long, List<string>>();

        return new OrderDetailResponseDto(
            order.OrderId,
            order.OrderCode,
            order.Status,
            order.RecipientName,
            order.RecipientPhone,
            order.ShippingAddress,
            order.Note,
            order.PaymentMethod,
            order.PaymentStatus,
            deadline,
            remaining,
            order.TotalAmount,
            order.DiscountAmount,
            order.ShippingFee,
            order.FinalAmount,
            shipment?.CarrierName,
            shipment?.TrackingNumber,
            order.CancelReason,
            order.RefundBankName,
            order.RefundAccountNumber,
            order.RefundAccountHolder,
            order.RefundTransactionRef,
            OrderStateMachine.FormatIsoUtc(order.RefundedAt),
            ret?.ReturnId,
            ret?.Status,
            ret?.Reason,
            ret?.RejectReason,
            ret?.InspectionResult,
            ret?.RefundAmount,
            OrderStateMachine.FormatIsoUtc(order.CreatedAt),
            OrderStateMachine.FormatIsoUtc(order.UpdatedAt),
            OrderStateMachine.FormatIsoUtc(order.CompletedAt),
            items.Select(i => new OrderItemResponseDto(
                i.OrderItemId,
                i.VariantId,
                i.Variant.ProductId,
                i.ProductNameSnapshot,
                i.SkuSnapshot,
                i.ColorSnapshot,
                i.RomSnapshot,
                i.ImageUrl,
                i.Price,
                i.Quantity,
                i.TotalPrice,
                itemImeis.TryGetValue(i.OrderItemId, out var imeiCodes) && imeiCodes.Count > 0 ? imeiCodes : null)).ToList(),
            history.Select(h => new OrderStatusHistoryResponseDto(
                h.HistoryId,
                h.PreviousStatus,
                h.NewStatus,
                h.Note,
                h.ChangedBy is not null ? $"{h.ChangedBy.FullName} ({h.ChangedBy.Role})" : "Hệ thống",
                OrderStateMachine.FormatIsoUtc(h.CreatedAt))).ToList());
    }

    private static CreateOrderResponseDto BuildCreateOrderResponse(OrderEntity order, int itemsCount)
    {
        string? deadline = null;
        long? remaining = null;
        if (order.Status == "PENDING_PAYMENT")
        {
            var exp = order.CreatedAt.AddMinutes(DefaultReservationMinutes);
            deadline = OrderStateMachine.FormatIsoUtc(exp);
            remaining = Math.Max(0, (long)(exp - DateTime.UtcNow).TotalSeconds);
        }

        return new CreateOrderResponseDto(
            order.OrderId,
            order.OrderCode,
            order.Status,
            order.TotalAmount,
            order.DiscountAmount,
            order.ShippingFee,
            order.FinalAmount,
            order.PaymentMethod,
            order.PaymentStatus,
            itemsCount,
            deadline,
            remaining,
            OrderStateMachine.FormatIsoUtc(order.CreatedAt));
    }
}
