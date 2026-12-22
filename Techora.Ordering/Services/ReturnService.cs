using Techora.Catalog.Entities;
using Techora.Commerce.Entities;
using Techora.Identity.Entities;
using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Techora.Commerce.Services;
using Techora.Ordering.Data;
using Techora.Ordering.Entities;
using Techora.Ordering.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Ordering.Services;

public interface IReturnService
{
    Task<List<AdminReturnItemResponseDto>> GetMyReturnsAsync(long userId, CancellationToken ct);
    Task<CreateReturnResponseDto> CreateReturnAsync(long userId, CreateReturnRequest request, CancellationToken ct);
    Task<AdminReturnListResponseDto> GetAdminReturnsAsync(
        int page, int size, string? status, string? orderCode, string? sortBy, string? sortDir, CancellationToken ct);
    Task<InspectReturnResponseDto> InspectReturnAsync(
        long staffUserId, long returnId, InspectReturnRequest request, CancellationToken ct);
}

public sealed class ReturnService : IReturnService
{
    private const int ReturnWindowDays = 7;
    private readonly IOrderingDbContext _db;
    private readonly IStockReservationService _stockReservation;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;
    private readonly IImeiManager? _imeiManager;

    public ReturnService(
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

    public async Task<List<AdminReturnItemResponseDto>> GetMyReturnsAsync(long userId, CancellationToken ct)
    {
        var rows = await _db.ReturnRequests
            .AsNoTracking()
            .Include(r => r.Order)
            .Include(r => r.RequestedBy)
            .Where(r => r.RequestedByUserId == userId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(MapReturnItem).ToList();
    }

    public async Task<CreateReturnResponseDto> CreateReturnAsync(
        long userId, CreateReturnRequest request, CancellationToken ct)
    {
        var order = await _db.Orders
            .Include(o => o.ReturnRequests)
            .FirstOrDefaultAsync(o => o.OrderId == request.OrderId!.Value, ct)
            ?? throw AppException.NotFound("Không tìm thấy đơn hàng!", "ERR_ORDER_NOT_FOUND");

        if (order.UserId != userId)
        {
            throw AppException.Forbidden("Bạn không có quyền gửi yêu cầu đổi trả cho đơn hàng này.");
        }

        if (order.Status is not ("COMPLETED" or "DELIVERED"))
        {
            throw AppException.BadRequest(
                "Chỉ được yêu cầu đổi trả với đơn hàng đã giao thành công (DELIVERED / COMPLETED).",
                "ERR_RETURN_ORDER_NOT_ELIGIBLE");
        }

        var now = DateTime.UtcNow;
        var referenceDate = order.CompletedAt ?? order.UpdatedAt;
        if ((now - referenceDate).TotalDays > ReturnWindowDays)
        {
            throw AppException.BadRequest(
                $"Đơn hàng đã quá thời hạn đổi trả {ReturnWindowDays} ngày kể từ khi nhận hàng.",
                "ERR_RETURN_WINDOW_EXPIRED");
        }

        var hasActiveReturn = order.ReturnRequests.Any(r => r.Status != "REJECTED");
        if (hasActiveReturn)
        {
            throw AppException.Conflict("Đơn hàng này đã có yêu cầu đổi trả đang xử lý hoặc đã được duyệt.", "ERR_RETURN_ALREADY_EXISTS");
        }

        var ret = new ReturnRequestEntity
        {
            OrderId = order.OrderId,
            RequestedByUserId = userId,
            Reason = request.Reason!.Trim(),
            Status = "PENDING",
            RefundAmount = order.FinalAmount,
            EvidenceImagesJson = JsonSerializer.Serialize(request.EvidenceImages ?? []),
            BankName = request.BankInfo?.BankName?.Trim(),
            BankAccountNumber = request.BankInfo?.BankAccountNumber?.Trim(),
            BankAccountHolder = request.BankInfo?.BankAccountHolder?.Trim(),
            RequestedItemsJson = request.Items is { Count: > 0 } ? JsonSerializer.Serialize(request.Items) : null,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.ReturnRequests.Add(ret);
        await _db.SaveChangesAsync(ct);
        _adminRealtime?.Publish("RETURNS", "CREATED", order.OrderCode, $"Khách gửi yêu cầu đổi trả cho đơn {order.OrderCode}.");

        return new CreateReturnResponseDto(
            ret.ReturnId,
            order.OrderId,
            order.OrderCode,
            ret.Status,
            ret.Reason,
            OrderStateMachine.FormatIsoUtc(ret.CreatedAt));
    }

    public async Task<AdminReturnListResponseDto> GetAdminReturnsAsync(
        int page, int size, string? status, string? orderCode, string? sortBy, string? sortDir, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = size is <= 0 or > 100 ? 20 : size;

        var query = _db.ReturnRequests
            .AsNoTracking()
            .Include(r => r.Order)
            .Include(r => r.RequestedBy)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(r => r.Status == st);
        }

        if (!string.IsNullOrWhiteSpace(orderCode))
        {
            var kw = orderCode.Trim().ToLowerInvariant();
            query = query.Where(r => r.Order.OrderCode.ToLower().Contains(kw));
        }

        var total = await query.LongCountAsync(ct);
        var asc = string.Equals(sortDir, "asc", StringComparison.OrdinalIgnoreCase);
        query = asc
            ? query.OrderBy(r => r.CreatedAt).ThenBy(r => r.ReturnId)
            : query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.ReturnId);

        var rows = await query
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var statusCounts = await _db.ReturnRequests
            .AsNoTracking()
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.LongCount() })
            .ToDictionaryAsync(x => x.Status, x => x.Count, ct);

        var totalPages = (int)Math.Ceiling(total / (double)safeSize);
        return new AdminReturnListResponseDto
        {
            Content = rows.Select(MapReturnItem).ToList(),
            Page = safePage,
            Size = safeSize,
            TotalElements = total,
            TotalPages = totalPages,
            HasNext = safePage < totalPages,
            StatusCounts = statusCounts
        };
    }

    public async Task<InspectReturnResponseDto> InspectReturnAsync(
        long staffUserId, long returnId, InspectReturnRequest request, CancellationToken ct)
    {
        var ret = await _db.ReturnRequests
            .Include(r => r.Order)
                .ThenInclude(o => o.Items)
            .FirstOrDefaultAsync(r => r.ReturnId == returnId, ct)
            ?? throw AppException.NotFound($"Không tìm thấy yêu cầu đổi trả ID {returnId}!", "ERR_RETURN_NOT_FOUND");

        if (ret.Status is "APPROVED" or "REJECTED")
        {
            throw AppException.BadRequest("Yêu cầu đổi trả đã được xử lý hoàn tất.", "ERR_RETURN_INVALID_STATE");
        }

        var targetStatus = request.Status!.Trim().ToUpperInvariant();
        if (targetStatus is not ("INSPECTING" or "APPROVED" or "REJECTED"))
        {
            throw AppException.BadRequest("Trạng thái thẩm định không hợp lệ (INSPECTING | APPROVED | REJECTED).", "INVALID_REQUEST");
        }

        var now = DateTime.UtcNow;
        ret.Status = targetStatus;
        ret.InspectionResult = request.InspectionResult!.Trim();
        ret.InspectedByUserId = staffUserId;
        ret.InspectedAt = now;
        ret.UpdatedAt = now;

        var restockedCount = 0;
        if (targetStatus == "APPROVED")
        {
            if (request.RefundAmount.HasValue && (request.RefundAmount.Value <= 0 || request.RefundAmount.Value > ret.Order.FinalAmount))
            {
                throw AppException.BadRequest(
                    "Số tiền hoàn trả phải lớn hơn 0 và không được vượt quá giá trị đơn hàng.",
                    "INVALID_REQUEST");
            }

            var orderedQtyByVariant = ret.Order.Items
                .GroupBy(i => i.VariantId)
                .ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));

            var itemsToRestock = request.RestockItems is { Count: > 0 }
                ? request.RestockItems
                : ret.Order.Items.Select(i => new RestockItemRequest(i.VariantId, i.Quantity, Intact: true)).ToList();

            var requestedQtyByVariant = new Dictionary<long, int>();
            foreach (var ri in itemsToRestock)
            {
                if (ri.Quantity <= 0 || !orderedQtyByVariant.TryGetValue(ri.VariantId, out var maxQty))
                {
                    throw AppException.BadRequest(
                        $"Sản phẩm hoàn kho không hợp lệ (VariantId #{ri.VariantId}, số lượng {ri.Quantity}).",
                        "INVALID_REQUEST");
                }
                requestedQtyByVariant[ri.VariantId] = requestedQtyByVariant.GetValueOrDefault(ri.VariantId) + ri.Quantity;
                if (requestedQtyByVariant[ri.VariantId] > maxQty)
                {
                    throw AppException.BadRequest(
                        $"Số lượng hoàn kho cho biến thể #{ri.VariantId} vượt quá số lượng đã mua trong đơn.",
                        "INVALID_REQUEST");
                }
            }

            ret.ApprovedAt = now;
            ret.RefundAmount = request.RefundAmount is > 0 ? request.RefundAmount.Value : ret.Order.FinalAmount;
            ret.RestockedItemsJson = JsonSerializer.Serialize(itemsToRestock);

            await using var tx = _db.Database.IsRelational() ? await _db.Database.BeginTransactionAsync(ct) : null;

            var variantIds = itemsToRestock.Select(x => x.VariantId).Distinct().ToList();
            var invMap = await _db.Inventories
                .AsNoTracking()
                .Where(i => variantIds.Contains(i.VariantId))
                .ToDictionaryAsync(i => i.VariantId, i => i.OnHandQty, ct);

            foreach (var ri in itemsToRestock)
            {
                var qtyBefore = invMap.GetValueOrDefault(ri.VariantId, 0);
                if (ri.Intact)
                {
                    var updatedBefore = await _stockReservation.RestockOnHandAsync(ri.VariantId, ri.Quantity, now, ct);
                    if (updatedBefore.HasValue)
                    {
                        qtyBefore = updatedBefore.Value;
                        restockedCount++;
                    }
                }
                if (_imeiManager is not null)
                {
                    await _imeiManager.HandleReturnImeisAsync(
                        ret.OrderId, ri.VariantId, ri.Quantity, ri.Intact, staffUserId, ret.InspectionResult, ct);
                }

                _db.InventoryTransactions.Add(new InventoryTransactionEntity
                {
                    VariantId = ri.VariantId,
                    OrderId = ret.OrderId,
                    PerformedByUserId = staffUserId,
                    TransactionType = "RETURN",
                    FormCode = "MB04",
                    Quantity = ri.Intact ? ri.Quantity : 0,
                    QtyBefore = qtyBefore,
                    QtyAfter = ri.Intact ? qtyBefore + ri.Quantity : qtyBefore,
                    Reason = $"Nhập hoàn kho từ yêu cầu đổi trả #{ret.ReturnId}: {ret.InspectionResult}",
                    CreatedAt = now
                });
            }

            ret.Order.PaymentStatus = "REFUNDED";
            ret.Order.RefundedAt = now;
            ret.Order.UpdatedAt = now;

            _db.AuditLogs.Add(new AuditLogEntity
            {
                UserId = staffUserId,
                Action = "INSPECT_RETURN",
                EntityName = "ReturnRequests",
                EntityId = ret.ReturnId.ToString(CultureInfo.InvariantCulture),
                NewValue = $"status: {ret.Status}, refund: {ret.RefundAmount}",
                CreatedAt = now
            });

            await _db.SaveChangesAsync(ct);
            if (tx is not null)
            {
                await tx.CommitAsync(ct);
            }

            if (_storefrontRealtime is not null)
            {
                await _storefrontRealtime.NotifyUserOrderUpdatedAsync(
                    ret.RequestedByUserId, ret.OrderId, ret.Order.OrderCode, ret.Order.Status, ret.Order.PaymentStatus, ct);
                if (restockedCount > 0)
                {
                    await _storefrontRealtime.NotifyCatalogUpdatedAsync("INVENTORY", "RETURN_RESTOCKED", ret.OrderId, ct);
                }
            }
            _adminRealtime?.Publish("RETURNS", "APPROVED", ret.Order.OrderCode, $"Đã duyệt đổi trả đơn {ret.Order.OrderCode}.");

            return new InspectReturnResponseDto(
                ret.ReturnId,
                ret.OrderId,
                ret.Order.OrderCode,
                ret.Status,
                ret.InspectionResult,
                ret.RefundAmount,
                ret.RejectReason,
                restockedCount,
                OrderStateMachine.FormatIsoUtc(now));
        }
        else if (targetStatus == "REJECTED")
        {
            if (string.IsNullOrWhiteSpace(request.RejectReason))
            {
                throw AppException.BadRequest("Cần cung cấp lý do từ chối (rejectReason).", "INVALID_REQUEST");
            }
            ret.RejectReason = request.RejectReason.Trim();
        }

        _db.AuditLogs.Add(new AuditLogEntity
        {
            UserId = staffUserId,
            Action = "INSPECT_RETURN",
            EntityName = "ReturnRequests",
            EntityId = ret.ReturnId.ToString(CultureInfo.InvariantCulture),
            NewValue = $"status: {ret.Status}, refund: {ret.RefundAmount}",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        return new InspectReturnResponseDto(
            ret.ReturnId,
            ret.OrderId,
            ret.Order.OrderCode,
            ret.Status,
            ret.InspectionResult,
            ret.RefundAmount,
            ret.RejectReason,
            restockedCount,
            OrderStateMachine.FormatIsoUtc(now));
    }

    private static AdminReturnItemResponseDto MapReturnItem(ReturnRequestEntity r)
    {
        List<string> images = [];
        if (!string.IsNullOrWhiteSpace(r.EvidenceImagesJson))
        {
            try
            {
                images = JsonSerializer.Deserialize<List<string>>(r.EvidenceImagesJson) ?? [];
            }
            catch
            {
                images = [];
            }
        }

        return new AdminReturnItemResponseDto(
            r.ReturnId,
            r.OrderId,
            r.Order.OrderCode,
            r.RequestedBy?.FullName ?? r.Order.RecipientName,
            r.Reason,
            r.Status,
            r.RefundAmount,
            images,
            r.BankName,
            r.BankAccountNumber,
            r.BankAccountHolder,
            r.InspectionResult,
            r.RejectReason,
            OrderStateMachine.FormatIsoUtc(r.InspectedAt),
            OrderStateMachine.FormatIsoUtc(r.ApprovedAt),
            OrderStateMachine.FormatIsoUtc(r.CreatedAt));
    }
}
