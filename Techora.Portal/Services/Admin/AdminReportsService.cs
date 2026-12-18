using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Techora.Ordering.Entities;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Techora.Portal.Data;
using Techora.Portal.DTOs;

namespace Techora.Portal.Services;

public interface IAdminReportsService
{
    Task<List<TopSellingItemResponseDto>> GetTopSellingAsync(
        string metric, string scope, int limit, string timeRange, long? categoryId, CancellationToken ct);
    Task<SlowMovingReportResponseDto> GetSlowMovingAsync(
        int minDays, int maxUnitsSold, string? keyword, string severity, string sortBy, long? categoryId, CancellationToken ct);
    Task<RevenueAnalyticsResponseDto> GetRevenueAnalyticsAsync(string period, CancellationToken ct);
}

public sealed class AdminReportsService : IAdminReportsService
{
    private static readonly HashSet<string> ValidRevenueStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        "CONFIRMED", "PREPARING", "PICKED_UP", "SHIPPING", "DELIVERED", "COMPLETED"
    };

    private readonly IPortalDbContext _db;

    public AdminReportsService(IPortalDbContext db) => _db = db;

    public async Task<List<TopSellingItemResponseDto>> GetTopSellingAsync(
        string metric, string scope, int limit, string timeRange, long? categoryId, CancellationToken ct)
    {
        var safeLimit = Math.Clamp(limit, 1, 50);
        var now = DateTime.UtcNow;
        DateTime? cutoff = timeRange?.Trim().ToUpperInvariant() switch
        {
            "7DAYS" => now.AddDays(-7),
            "MONTH" => now.AddDays(-30),
            _ => null
        };

        var itemsQuery = _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Order)
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .Where(i => ValidRevenueStatuses.Contains(i.Order.Status));

        if (cutoff.HasValue)
        {
            itemsQuery = itemsQuery.Where(i => i.Order.CreatedAt >= cutoff.Value);
        }

        if (categoryId.HasValue)
        {
            itemsQuery = itemsQuery.Where(i => i.Variant.Product.CategoryId == categoryId.Value);
        }

        var rows = await itemsQuery.ToListAsync(ct);
        if (rows.Count == 0)
        {
            return [];
        }

        var variantIds = rows.Select(r => r.VariantId).Distinct().ToList();
        var invMap = await _db.Inventories
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, ct);

        var totalRevenueAll = rows.Sum(r => r.TotalPrice);
        var byProduct = string.Equals(scope, "PRODUCT", StringComparison.OrdinalIgnoreCase);

        var grouped = byProduct
            ? rows.GroupBy(r => r.Variant.ProductId).Select(g =>
            {
                var first = g.First();
                var rev = g.Sum(x => x.TotalPrice);
                var units = g.Sum(x => (long)x.Quantity);
                var orderCount = g.Select(x => x.OrderId).Distinct().Count();
                var prodVariantIds = g.Select(x => x.VariantId).Distinct().ToList();
                var onHand = prodVariantIds.Sum(id => invMap.TryGetValue(id, out var inv) ? inv.OnHandQty : 0);
                var avail = prodVariantIds.Sum(id => invMap.TryGetValue(id, out var inv) ? inv.AvailableQty : 0);
                return new
                {
                    first.Variant.ProductId,
                    first.VariantId,
                    Sku = first.SkuSnapshot,
                    ProductName = first.ProductNameSnapshot,
                    Color = first.ColorSnapshot,
                    Rom = first.RomSnapshot,
                    first.ImageUrl,
                    UnitPrice = first.Price,
                    UnitsSold = units,
                    TotalRevenue = rev,
                    OnHandQty = onHand,
                    AvailableQty = avail,
                    OrderCount = orderCount
                };
            }).ToList()
            : rows.GroupBy(r => r.VariantId).Select(g =>
            {
                var first = g.First();
                var rev = g.Sum(x => x.TotalPrice);
                var units = g.Sum(x => (long)x.Quantity);
                var orderCount = g.Select(x => x.OrderId).Distinct().Count();
                var inv = invMap.GetValueOrDefault(first.VariantId);
                return new
                {
                    first.Variant.ProductId,
                    first.VariantId,
                    Sku = first.SkuSnapshot,
                    ProductName = first.ProductNameSnapshot,
                    Color = first.ColorSnapshot,
                    Rom = first.RomSnapshot,
                    first.ImageUrl,
                    UnitPrice = first.Price,
                    UnitsSold = units,
                    TotalRevenue = rev,
                    OnHandQty = inv?.OnHandQty ?? 0,
                    AvailableQty = inv?.AvailableQty ?? 0,
                    OrderCount = orderCount
                };
            }).ToList();

        var ordered = string.Equals(metric, "UNITS", StringComparison.OrdinalIgnoreCase)
            ? grouped.OrderByDescending(x => x.UnitsSold).ThenByDescending(x => x.TotalRevenue).Take(safeLimit).ToList()
            : grouped.OrderByDescending(x => x.TotalRevenue).ThenByDescending(x => x.UnitsSold).Take(safeLimit).ToList();

        var result = new List<TopSellingItemResponseDto>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var x = ordered[i];
            var share = totalRevenueAll > 0
                ? (int)Math.Round(x.TotalRevenue * 100m / totalRevenueAll, 0, MidpointRounding.AwayFromZero)
                : 0;
            result.Add(new TopSellingItemResponseDto(
                i + 1,
                x.ProductId,
                x.VariantId,
                x.Sku,
                x.ProductName,
                x.Color,
                x.Rom,
                x.ImageUrl,
                x.UnitPrice,
                x.UnitsSold,
                x.TotalRevenue,
                share,
                x.OnHandQty,
                x.AvailableQty,
                x.OrderCount));
        }

        return result;
    }

    public async Task<SlowMovingReportResponseDto> GetSlowMovingAsync(
        int minDays, int maxUnitsSold, string? keyword, string severity, string sortBy, long? categoryId, CancellationToken ct)
    {
        var safeMinDays = Math.Max(1, minDays);
        var safeMaxUnits = Math.Max(0, maxUnitsSold);
        var now = DateTime.UtcNow;
        var windowStart = now.AddDays(-safeMinDays);

        var invQuery = _db.Inventories
            .AsNoTracking()
            .Include(i => i.Variant)
                .ThenInclude(v => v.Product)
            .Where(i => i.OnHandQty > 0);

        if (categoryId.HasValue)
        {
            invQuery = invQuery.Where(i => i.Variant.Product.CategoryId == categoryId.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLowerInvariant();
            invQuery = invQuery.Where(i =>
                i.Variant.Sku.ToLower().Contains(kw)
                || i.Variant.Product.Name.ToLower().Contains(kw));
        }

        var inventories = await invQuery.ToListAsync(ct);

        var recentSoldByVariant = await _db.OrderItems
            .AsNoTracking()
            .Include(oi => oi.Order)
            .Where(oi => oi.Order.CreatedAt >= windowStart && ValidRevenueStatuses.Contains(oi.Order.Status))
            .GroupBy(oi => oi.VariantId)
            .Select(g => new { VariantId = g.Key, Units = g.Sum(x => (long)x.Quantity) })
            .ToDictionaryAsync(x => x.VariantId, x => x.Units, ct);

        var items = new List<SlowMovingItemResponseDto>();
        foreach (var inv in inventories)
        {
            var sold = recentSoldByVariant.GetValueOrDefault(inv.VariantId, 0L);
            if (sold > safeMaxUnits) continue;

            var daysInStock = Math.Max(1, (int)(now - inv.Variant.CreatedAt).TotalDays);
            var unitPrice = inv.Variant.SalePrice > 0 ? inv.Variant.SalePrice : inv.Variant.ListPrice;
            var capital = unitPrice * inv.OnHandQty;
            var itemSeverity = sold == 0 && inv.OnHandQty >= 5 ? "CRITICAL" : "WARNING";

            if (!string.IsNullOrWhiteSpace(severity)
                && !severity.Equals("ALL", StringComparison.OrdinalIgnoreCase)
                && !itemSeverity.Equals(severity.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var suggestion = itemSeverity == "CRITICAL"
                ? "Đề xuất chạy Flash Sale giảm 15-20% hoặc tặng kèm phụ kiện để giải phóng vốn."
                : "Đề xuất gắn voucher giảm giá đơn hàng để kích cầu.";

            items.Add(new SlowMovingItemResponseDto(
                inv.VariantId,
                inv.Variant.ProductId,
                inv.Variant.Sku,
                inv.Variant.Product.Name,
                inv.Variant.Color,
                inv.Variant.RomGb.HasValue ? $"{inv.Variant.RomGb}GB" : null,
                inv.OnHandQty,
                inv.AvailableQty,
                sold,
                daysInStock,
                unitPrice,
                capital,
                itemSeverity,
                suggestion));
        }

        items = (sortBy?.Trim().ToUpperInvariant()) switch
        {
            "STOCK" => items.OrderByDescending(i => i.OnHandQty).ThenByDescending(i => i.CapitalTiedUp).ToList(),
            "AGE" => items.OrderByDescending(i => i.DaysInStock).ThenByDescending(i => i.CapitalTiedUp).ToList(),
            _ => items.OrderByDescending(i => i.CapitalTiedUp).ThenByDescending(i => i.OnHandQty).ToList()
        };

        return new SlowMovingReportResponseDto(
            items,
            items.Count,
            items.Sum(i => i.CapitalTiedUp),
            items.Sum(i => (long)i.OnHandQty));
    }

    public async Task<RevenueAnalyticsResponseDto> GetRevenueAnalyticsAsync(string period, CancellationToken ct)
    {
        var normalizedPeriod = period?.Trim().ToUpperInvariant() switch
        {
            "WEEK" => "WEEK",
            "MONTH" => "MONTH",
            _ => "DAY"
        };

        var now = DateTime.UtcNow;
        var allOrders = await _db.Orders
            .AsNoTracking()
            .Where(o => ValidRevenueStatuses.Contains(o.Status))
            .ToListAsync(ct);

        var allTimeRevenue = allOrders.Sum(o => o.FinalAmount);
        var allTimeCount = allOrders.LongCount();

        var windowStart = normalizedPeriod switch
        {
            "WEEK" => now.Date.AddDays(-7 * 11),
            "MONTH" => new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11),
            _ => now.Date.AddDays(-29)
        };

        var periodOrders = allOrders.Where(o => o.CreatedAt >= windowStart).ToList();
        var periodRevenue = periodOrders.Sum(o => o.FinalAmount);
        var periodCount = periodOrders.LongCount();
        var aov = periodCount > 0 ? Math.Round(periodRevenue / periodCount, 0, MidpointRounding.AwayFromZero) : 0m;

        // Tính % tăng trưởng so với tháng trước
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var prevMonthStart = currentMonthStart.AddMonths(-1);
        var curMonthRev = allOrders.Where(o => o.CreatedAt >= currentMonthStart).Sum(o => o.FinalAmount);
        var prevMonthRev = allOrders.Where(o => o.CreatedAt >= prevMonthStart && o.CreatedAt < currentMonthStart).Sum(o => o.FinalAmount);
        var momGrowth = prevMonthRev > 0
            ? Math.Round((double)((curMonthRev - prevMonthRev) * 100m / prevMonthRev), 2)
            : (curMonthRev > 0 ? 100.0 : 0.0);

        var timeline = BuildTimeline(normalizedPeriod, periodOrders, now);

        // Phân tách doanh thu theo danh mục và thương hiệu trong khoảng thời gian chọn
        var periodOrderIds = periodOrders.Select(o => o.OrderId).ToList();
        var periodItems = periodOrderIds.Count == 0
            ? []
            : await _db.OrderItems
                .AsNoTracking()
                .Include(i => i.Variant)
                    .ThenInclude(v => v.Product)
                        .ThenInclude(p => p.Category)
                .Include(i => i.Variant)
                    .ThenInclude(v => v.Product)
                        .ThenInclude(p => p.Brand)
                .Where(i => periodOrderIds.Contains(i.OrderId))
                .ToListAsync(ct);

        var itemsTotalRev = periodItems.Sum(i => i.TotalPrice);

        var byCategory = periodItems
            .GroupBy(i => new { i.Variant.Product.CategoryId, Name = i.Variant.Product.Category.Name })
            .Select(g =>
            {
                var rev = g.Sum(x => x.TotalPrice);
                var pct = itemsTotalRev > 0 ? Math.Round((double)(rev * 100m / itemsTotalRev), 2) : 0.0;
                return new RevenueCategoryBreakdownDto(g.Key.CategoryId, g.Key.Name, rev, g.Sum(x => (long)x.Quantity), pct);
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        var byBrand = periodItems
            .GroupBy(i => new { i.Variant.Product.BrandId, Name = i.Variant.Product.Brand.Name })
            .Select(g =>
            {
                var rev = g.Sum(x => x.TotalPrice);
                var pct = itemsTotalRev > 0 ? Math.Round((double)(rev * 100m / itemsTotalRev), 2) : 0.0;
                return new RevenueBrandBreakdownDto(g.Key.BrandId, g.Key.Name, rev, g.Sum(x => (long)x.Quantity), pct);
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();

        return new RevenueAnalyticsResponseDto(
            normalizedPeriod,
            allTimeRevenue,
            allTimeCount,
            periodRevenue,
            periodCount,
            aov,
            momGrowth,
            timeline,
            byCategory,
            byBrand);
    }

    private static List<RevenueTimelinePointDto> BuildTimeline(
        string period, List<OrderEntity> orders, DateTime now)
    {
        var points = new List<RevenueTimelinePointDto>();
        if (period == "MONTH")
        {
            var start = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11);
            for (var i = 0; i < 12; i++)
            {
                var mStart = start.AddMonths(i);
                var mEnd = mStart.AddMonths(1);
                var bucket = orders.Where(o => o.CreatedAt >= mStart && o.CreatedAt < mEnd).ToList();
                points.Add(new RevenueTimelinePointDto(
                    mStart.ToString("MM/yyyy", CultureInfo.InvariantCulture),
                    mStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    bucket.Sum(o => o.FinalAmount),
                    bucket.LongCount()));
            }
            return points;
        }

        if (period == "WEEK")
        {
            var start = now.Date.AddDays(-7 * 11);
            for (var i = 0; i < 12; i++)
            {
                var wStart = start.AddDays(i * 7);
                var wEnd = wStart.AddDays(7);
                var bucket = orders.Where(o => o.CreatedAt >= wStart && o.CreatedAt < wEnd).ToList();
                points.Add(new RevenueTimelinePointDto(
                    $"T{i + 1} ({wStart:dd/MM})",
                    wStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    bucket.Sum(o => o.FinalAmount),
                    bucket.LongCount()));
            }
            return points;
        }

        // Thống kê theo ngày (30 ngày gần nhất)
        var dayStart = now.Date.AddDays(-29);
        for (var i = 0; i < 30; i++)
        {
            var d = dayStart.AddDays(i);
            var dNext = d.AddDays(1);
            var bucket = orders.Where(o => o.CreatedAt >= d && o.CreatedAt < dNext).ToList();
            points.Add(new RevenueTimelinePointDto(
                d.ToString("dd/MM", CultureInfo.InvariantCulture),
                d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                bucket.Sum(o => o.FinalAmount),
                bucket.LongCount()));
        }
        return points;
    }
}
