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
            .Where(i => ValidRevenueStatuses.Contains(i.Order.Status));

        if (cutoff.HasValue)
        {
            itemsQuery = itemsQuery.Where(i => i.Order.CreatedAt >= cutoff.Value);
        }

        if (categoryId.HasValue)
        {
            itemsQuery = itemsQuery.Where(i => i.Variant.Product.CategoryId == categoryId.Value);
        }

        var totalRevenueAll = await itemsQuery.SumAsync(i => (decimal?)i.TotalPrice, ct) ?? 0m;
        if (totalRevenueAll == 0m && !await itemsQuery.AnyAsync(ct))
        {
            return [];
        }

        var byProduct = string.Equals(scope, "PRODUCT", StringComparison.OrdinalIgnoreCase);
        var sortByUnits = string.Equals(metric, "UNITS", StringComparison.OrdinalIgnoreCase);

        if (byProduct)
        {
            var prodGroupedQuery = itemsQuery
                .GroupBy(r => r.Variant.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    UnitsSold = g.Sum(x => (long)x.Quantity),
                    TotalRevenue = g.Sum(x => x.TotalPrice),
                    OrderCount = g.Select(x => x.OrderId).Distinct().Count()
                });

            var topProducts = await (sortByUnits
                    ? prodGroupedQuery.OrderByDescending(x => x.UnitsSold).ThenByDescending(x => x.TotalRevenue)
                    : prodGroupedQuery.OrderByDescending(x => x.TotalRevenue).ThenByDescending(x => x.UnitsSold))
                .Take(safeLimit)
                .ToListAsync(ct);

            var topProductIds = topProducts.Select(x => x.ProductId).ToList();
            var sampleItems = await itemsQuery
                .Where(i => topProductIds.Contains(i.Variant.ProductId))
                .Select(i => new
                {
                    i.Variant.ProductId,
                    i.VariantId,
                    i.SkuSnapshot,
                    i.ProductNameSnapshot,
                    i.ColorSnapshot,
                    i.RomSnapshot,
                    i.ImageUrl,
                    i.Price
                })
                .ToListAsync(ct);

            var invByProduct = await _db.Inventories
                .AsNoTracking()
                .Where(i => topProductIds.Contains(i.Variant.ProductId))
                .GroupBy(i => i.Variant.ProductId)
                .Select(g => new
                {
                    ProductId = g.Key,
                    OnHandQty = g.Sum(x => x.OnHandQty),
                    AvailableQty = g.Sum(x => x.OnHandQty > x.ReservedQty ? x.OnHandQty - x.ReservedQty : 0)
                })
                .ToDictionaryAsync(x => x.ProductId, ct);

            var sampleMap = sampleItems
                .GroupBy(x => x.ProductId)
                .ToDictionary(g => g.Key, g => g.First());

            var prodResult = new List<TopSellingItemResponseDto>(topProducts.Count);
            for (var i = 0; i < topProducts.Count; i++)
            {
                var x = topProducts[i];
                var sample = sampleMap[x.ProductId];
                var inv = invByProduct.GetValueOrDefault(x.ProductId);
                var share = totalRevenueAll > 0
                    ? (int)Math.Round(x.TotalRevenue * 100m / totalRevenueAll, 0, MidpointRounding.AwayFromZero)
                    : 0;
                prodResult.Add(new TopSellingItemResponseDto(
                    i + 1,
                    x.ProductId,
                    sample.VariantId,
                    sample.SkuSnapshot,
                    sample.ProductNameSnapshot,
                    sample.ColorSnapshot,
                    sample.RomSnapshot,
                    sample.ImageUrl,
                    sample.Price,
                    x.UnitsSold,
                    x.TotalRevenue,
                    share,
                    inv?.OnHandQty ?? 0,
                    inv?.AvailableQty ?? 0,
                    x.OrderCount));
            }
            return prodResult;
        }

        var varGroupedQuery = itemsQuery
            .GroupBy(r => r.VariantId)
            .Select(g => new
            {
                VariantId = g.Key,
                UnitsSold = g.Sum(x => (long)x.Quantity),
                TotalRevenue = g.Sum(x => x.TotalPrice),
                OrderCount = g.Select(x => x.OrderId).Distinct().Count()
            });

        var topVariants = await (sortByUnits
                ? varGroupedQuery.OrderByDescending(x => x.UnitsSold).ThenByDescending(x => x.TotalRevenue)
                : varGroupedQuery.OrderByDescending(x => x.TotalRevenue).ThenByDescending(x => x.UnitsSold))
            .Take(safeLimit)
            .ToListAsync(ct);

        var topVariantIds = topVariants.Select(x => x.VariantId).ToList();
        var variantSamples = await itemsQuery
            .Where(i => topVariantIds.Contains(i.VariantId))
            .Select(i => new
            {
                i.Variant.ProductId,
                i.VariantId,
                i.SkuSnapshot,
                i.ProductNameSnapshot,
                i.ColorSnapshot,
                i.RomSnapshot,
                i.ImageUrl,
                i.Price
            })
            .ToListAsync(ct);

        var varSampleMap = variantSamples
            .GroupBy(x => x.VariantId)
            .ToDictionary(g => g.Key, g => g.First());

        var invMap = await _db.Inventories
            .AsNoTracking()
            .Where(i => topVariantIds.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, ct);

        var result = new List<TopSellingItemResponseDto>(topVariants.Count);
        for (var i = 0; i < topVariants.Count; i++)
        {
            var x = topVariants[i];
            var sample = varSampleMap[x.VariantId];
            var inv = invMap.GetValueOrDefault(x.VariantId);
            var share = totalRevenueAll > 0
                ? (int)Math.Round(x.TotalRevenue * 100m / totalRevenueAll, 0, MidpointRounding.AwayFromZero)
                : 0;
            result.Add(new TopSellingItemResponseDto(
                i + 1,
                sample.ProductId,
                x.VariantId,
                sample.SkuSnapshot,
                sample.ProductNameSnapshot,
                sample.ColorSnapshot,
                sample.RomSnapshot,
                sample.ImageUrl,
                sample.Price,
                x.UnitsSold,
                x.TotalRevenue,
                share,
                inv?.OnHandQty ?? 0,
                inv?.AvailableQty ?? 0,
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
        var baseOrdersQuery = _db.Orders
            .AsNoTracking()
            .Where(o => ValidRevenueStatuses.Contains(o.Status));

        var allTimeSummary = await baseOrdersQuery
            .GroupBy(_ => 1)
            .Select(g => new { Revenue = g.Sum(o => o.FinalAmount), Count = g.LongCount() })
            .FirstOrDefaultAsync(ct);

        var allTimeRevenue = allTimeSummary?.Revenue ?? 0m;
        var allTimeCount = allTimeSummary?.Count ?? 0L;

        var windowStart = normalizedPeriod switch
        {
            "WEEK" => now.Date.AddDays(-7 * 11),
            "MONTH" => new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-11),
            _ => now.Date.AddDays(-29)
        };

        var periodOrders = await baseOrdersQuery
            .Where(o => o.CreatedAt >= windowStart)
            .Select(o => new { o.CreatedAt, o.FinalAmount })
            .ToListAsync(ct);

        var periodRevenue = periodOrders.Sum(o => o.FinalAmount);
        var periodCount = periodOrders.LongCount();
        var aov = periodCount > 0 ? Math.Round(periodRevenue / periodCount, 0, MidpointRounding.AwayFromZero) : 0m;

        // Tính % tăng trưởng so với tháng trước trực tiếp bằng SQL.
        var currentMonthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var prevMonthStart = currentMonthStart.AddMonths(-1);
        var curMonthRev = await baseOrdersQuery
            .Where(o => o.CreatedAt >= currentMonthStart)
            .SumAsync(o => (decimal?)o.FinalAmount, ct) ?? 0m;
        var prevMonthRev = await baseOrdersQuery
            .Where(o => o.CreatedAt >= prevMonthStart && o.CreatedAt < currentMonthStart)
            .SumAsync(o => (decimal?)o.FinalAmount, ct) ?? 0m;
        var momGrowth = prevMonthRev > 0
            ? Math.Round((double)((curMonthRev - prevMonthRev) * 100m / prevMonthRev), 2)
            : (curMonthRev > 0 ? 100.0 : 0.0);

        var timeline = BuildTimeline(
            normalizedPeriod,
            periodOrders.Select(o => (o.CreatedAt, o.FinalAmount)).ToList(),
            now);

        var periodItemsQuery = _db.OrderItems
            .AsNoTracking()
            .Where(i => i.Order.CreatedAt >= windowStart && ValidRevenueStatuses.Contains(i.Order.Status));

        var catRows = await periodItemsQuery
            .GroupBy(i => new { i.Variant.Product.CategoryId, Name = i.Variant.Product.Category.Name })
            .Select(g => new
            {
                g.Key.CategoryId,
                g.Key.Name,
                Revenue = g.Sum(x => x.TotalPrice),
                Units = g.Sum(x => (long)x.Quantity)
            })
            .OrderByDescending(x => x.Revenue)
            .ToListAsync(ct);

        var itemsTotalRev = catRows.Sum(x => x.Revenue);
        var byCategory = catRows.Select(x => new RevenueCategoryBreakdownDto(
            x.CategoryId,
            x.Name,
            x.Revenue,
            x.Units,
            itemsTotalRev > 0 ? Math.Round((double)(x.Revenue * 100m / itemsTotalRev), 2) : 0.0)).ToList();

        var brandRows = await periodItemsQuery
            .GroupBy(i => new { i.Variant.Product.BrandId, Name = i.Variant.Product.Brand.Name })
            .Select(g => new
            {
                g.Key.BrandId,
                g.Key.Name,
                Revenue = g.Sum(x => x.TotalPrice),
                Units = g.Sum(x => (long)x.Quantity)
            })
            .OrderByDescending(x => x.Revenue)
            .ToListAsync(ct);

        var byBrand = brandRows.Select(x => new RevenueBrandBreakdownDto(
            x.BrandId,
            x.Name,
            x.Revenue,
            x.Units,
            itemsTotalRev > 0 ? Math.Round((double)(x.Revenue * 100m / itemsTotalRev), 2) : 0.0)).ToList();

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
        string period, List<(DateTime CreatedAt, decimal FinalAmount)> orders, DateTime now)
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
