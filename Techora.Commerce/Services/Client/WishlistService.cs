using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Commerce.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface IWishlistService
{
    Task<WishlistListResponseDto> GetMyWishlistAsync(long userId, int page, int size, CancellationToken ct);
    Task<WishlistToggleResponseDto> ToggleAsync(long userId, WishlistToggleRequest request, CancellationToken ct);
}

public sealed class WishlistService : IWishlistService
{
    private readonly ICommerceDbContext _db;

    public WishlistService(ICommerceDbContext db) => _db = db;

    public async Task<WishlistListResponseDto> GetMyWishlistAsync(long userId, int page, int size, CancellationToken ct)
    {
        var safePage = Math.Max(page, 1);
        var safeSize = Math.Clamp(size, 1, 100);

        var query = _db.Wishlists
            .AsNoTracking()
            .Include(w => w.Product)
            .Where(w => w.UserId == userId);

        var total = await query.LongCountAsync(ct);
        var wishlists = await query
            .OrderByDescending(w => w.CreatedAt)
            .ThenByDescending(w => w.WishlistId)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var productIds = wishlists.Select(w => w.ProductId).Distinct().ToList();

        var imagesByProduct = productIds.Count == 0
            ? new Dictionary<long, List<string>>()
            : (await _db.ProductImages.AsNoTracking()
                .Where(img => productIds.Contains(img.ProductId) && img.IsPrimary)
                .OrderBy(img => img.SortOrder)
                .ToListAsync(ct))
                .GroupBy(img => img.ProductId)
                .ToDictionary(g => g.Key, g => g.Select(x => x.ImageUrl).ToList());

        var specsByProduct = productIds.Count == 0
            ? new Dictionary<long, List<string>>()
            : (await _db.ProductSpecs.AsNoTracking()
                .Where(s => productIds.Contains(s.ProductId))
                .OrderBy(s => s.SortOrder)
                .ToListAsync(ct))
                .GroupBy(s => s.ProductId)
                .ToDictionary(g => g.Key, g => g.Select(x => $"{x.SpecName}: {x.SpecValue}").ToList());

        var variantsByProduct = productIds.Count == 0
            ? new Dictionary<long, List<ProductVariantEntity>>()
            : (await _db.ProductVariants.AsNoTracking()
                .Where(v => productIds.Contains(v.ProductId))
                .ToListAsync(ct))
                .GroupBy(v => v.ProductId)
                .ToDictionary(g => g.Key, g => g.ToList());

        var items = wishlists.Select(w =>
        {
            var p = w.Product;
            var imgs = imagesByProduct.GetValueOrDefault(p.ProductId, []);
            var specs = specsByProduct.GetValueOrDefault(p.ProductId, []);
            var variants = variantsByProduct.GetValueOrDefault(p.ProductId, []);

            decimal? priceFrom = variants.Count > 0
                ? variants.Select(v => v.SalePrice > 0 ? v.SalePrice : v.ListPrice).Min()
                : null;

            return new WishlistProductResponseDto(
                w.WishlistId,
                p.ProductId,
                p.Name,
                null,
                imgs.FirstOrDefault(),
                priceFrom,
                priceFrom,
                p.Status,
                imgs,
                specs,
                variants.Count,
                w.CreatedAt);
        }).ToList();

        var pageInfo = PageResponse<WishlistProductResponseDto>.Of(items, safePage, safeSize, total);
        return new WishlistListResponseDto(items, total, pageInfo);
    }

    public async Task<WishlistToggleResponseDto> ToggleAsync(long userId, WishlistToggleRequest request, CancellationToken ct)
    {
        if (request.ProductId is null or <= 0)
        {
            throw AppException.BadRequest("Sản phẩm không tồn tại.", "INVALID_REQUEST");
        }

        var productExists = await _db.Products
            .AsNoTracking()
            .AnyAsync(p => p.ProductId == request.ProductId.Value, ct);
        if (!productExists)
        {
            throw AppException.BadRequest("Sản phẩm không tồn tại.", "INVALID_REQUEST");
        }

        var existing = await _db.Wishlists
            .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == request.ProductId.Value, ct);

        if (existing is not null)
        {
            _db.Wishlists.Remove(existing);
            await _db.SaveChangesAsync(ct);
            return new WishlistToggleResponseDto(
                request.ProductId.Value,
                false,
                "Đã bỏ sản phẩm khỏi danh sách yêu thích.");
        }

        _db.Wishlists.Add(new WishlistEntity
        {
            UserId = userId,
            ProductId = request.ProductId.Value,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync(ct);

        return new WishlistToggleResponseDto(
            request.ProductId.Value,
            true,
            "Đã thêm sản phẩm vào danh sách yêu thích.");
    }
}
