using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Data;
using Techora.Catalog.Entities;
using Techora.Catalog.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Catalog.Services;

public interface IReviewService
{
    Task<ProductReviewsResponseDto> GetProductReviewsAsync(long productId, int page, int size, CancellationToken ct = default);
    Task<ReviewItemDto> CreateReviewAsync(long userId, CreateReviewRequest request, CancellationToken ct = default);
    Task<List<long>> GetMyReviewedItemIdsAsync(long userId, CancellationToken ct = default);
    Task<AdminReviewsResponseDto> GetAdminReviewsAsync(int page, int size, string? status, int? rating, string? search, CancellationToken ct = default);
    Task<ReviewItemDto> ReplyReviewAsync(long reviewId, string reply, CancellationToken ct = default);
    Task<ReviewItemDto> UpdateVisibilityAsync(long reviewId, string status, CancellationToken ct = default);
}

public sealed class ReviewService : IReviewService
{
    private readonly ICatalogDbContext _db;
    private readonly IOrderPurchaseVerifier _purchaseVerifier;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;

    public ReviewService(
        ICatalogDbContext db,
        IOrderPurchaseVerifier purchaseVerifier,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null)
    {
        _db = db;
        _purchaseVerifier = purchaseVerifier;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
    }

    public async Task<ProductReviewsResponseDto> GetProductReviewsAsync(long productId, int page, int size, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(size, 1, 50);

        var query = _db.Reviews
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Product)
            .Include(r => r.Images)
            .Where(r => r.ProductId == productId && r.Status != "HIDDEN")
            .OrderByDescending(r => r.CreatedAt);

        var total = await query.CountAsync(ct);
        var avg = total > 0 ? Math.Round(await query.AverageAsync(r => (double)r.Rating, ct), 1) : 0.0;
        var totalPages = (int)Math.Ceiling(total / (double)safeSize);

        var items = await query
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        return new ProductReviewsResponseDto(
            items.Select(MapReview).ToList(),
            total,
            avg,
            new ReviewPageInfoDto(safePage, safeSize, totalPages, total, safePage < totalPages));
    }

    public async Task<ReviewItemDto> CreateReviewAsync(long userId, CreateReviewRequest request, CancellationToken ct = default)
    {
        if (!await _db.Products.AnyAsync(p => p.ProductId == request.ProductId, ct))
            throw AppException.NotFound("Không tìm thấy sản phẩm.");

        if (!request.OrderItemId.HasValue || request.OrderItemId.Value <= 0)
        {
            throw AppException.Forbidden("Bạn chỉ có thể đánh giá sản phẩm từ đơn hàng đã giao thành công của mình.");
        }

        if (await _db.Reviews.AnyAsync(r => r.UserId == userId && r.OrderItemId == request.OrderItemId.Value, ct))
        {
            throw AppException.Conflict("Bạn đã đánh giá sản phẩm thuộc đơn hàng này rồi.");
        }

        var isVerifiedPurchase = await _purchaseVerifier.VerifyDeliveredPurchaseAsync(
            userId, request.OrderItemId.Value, request.ProductId, ct);
        if (!isVerifiedPurchase)
        {
            throw AppException.Forbidden("Bạn chỉ có thể đánh giá sản phẩm từ đơn hàng đã giao thành công của mình.");
        }

        var entity = new ReviewEntity
        {
            ProductId = request.ProductId,
            UserId = userId,
            OrderItemId = request.OrderItemId,
            Rating = request.Rating,
            Comment = request.Comment.Trim(),
            Status = "VISIBLE",
            IsVerifiedPurchase = isVerifiedPurchase
        };

        if (request.ImageUrls is { Count: > 0 })
        {
            var idx = 0;
            foreach (var url in request.ImageUrls.Take(5))
            {
                if (!string.IsNullOrWhiteSpace(url))
                {
                    entity.Images.Add(new ReviewImageEntity { ImageUrl = url.Trim(), SortOrder = idx++ });
                }
            }
        }

        _db.Reviews.Add(entity);
        await _db.SaveChangesAsync(ct);

        var loaded = await _db.Reviews.AsNoTracking()
            .Include(r => r.User).Include(r => r.Product).Include(r => r.Images)
            .FirstAsync(r => r.ReviewId == entity.ReviewId, ct);

        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("REVIEWS", "CREATED", entity.ProductId, ct);
        }
        _adminRealtime?.Publish("REVIEWS", "CREATED", entity.ReviewId.ToString(), $"Có đánh giá mới cho sản phẩm #{entity.ProductId}.");

        return MapReview(loaded);
    }

    public async Task<List<long>> GetMyReviewedItemIdsAsync(long userId, CancellationToken ct = default) =>
        await _db.Reviews.AsNoTracking()
            .Where(r => r.UserId == userId && r.OrderItemId.HasValue)
            .Select(r => r.OrderItemId!.Value)
            .Distinct()
            .ToListAsync(ct);

    public async Task<AdminReviewsResponseDto> GetAdminReviewsAsync(int page, int size, string? status, int? rating, string? search, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(size, 1, 100);

        var query = _db.Reviews
            .AsNoTracking()
            .Include(r => r.User)
            .Include(r => r.Product)
            .Include(r => r.Images)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var st = status.Trim().ToUpperInvariant();
            query = query.Where(r => r.Status == st);
        }

        if (rating.HasValue)
        {
            query = query.Where(r => r.Rating == rating.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(r =>
                r.Comment.ToLower().Contains(term) ||
                r.Product.Name.ToLower().Contains(term) ||
                r.User.FullName.ToLower().Contains(term));
        }

        var total = await query.LongCountAsync(ct);
        var totalPages = (int)Math.Ceiling(total / (double)safeSize);

        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        return new AdminReviewsResponseDto(
            items.Select(MapReview).ToList(),
            new ReviewPageInfoDto(safePage, safeSize, totalPages, total, safePage < totalPages));
    }

    public async Task<ReviewItemDto> ReplyReviewAsync(long reviewId, string reply, CancellationToken ct = default)
    {
        var entity = await _db.Reviews
            .Include(r => r.User).Include(r => r.Product).Include(r => r.Images)
            .FirstOrDefaultAsync(r => r.ReviewId == reviewId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đánh giá.");

        entity.Reply = reply.Trim();
        entity.RepliedAt = DateTime.UtcNow;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("REVIEWS", "REPLIED", entity.ProductId, ct);
        }
        return MapReview(entity);
    }

    public async Task<ReviewItemDto> UpdateVisibilityAsync(long reviewId, string status, CancellationToken ct = default)
    {
        var entity = await _db.Reviews
            .Include(r => r.User).Include(r => r.Product).Include(r => r.Images)
            .FirstOrDefaultAsync(r => r.ReviewId == reviewId, ct)
            ?? throw AppException.NotFound("Không tìm thấy đánh giá.");

        var normalized = status.Trim().ToUpperInvariant();
        entity.Status = normalized == "HIDDEN" ? "HIDDEN" : "VISIBLE";
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("REVIEWS", "VISIBILITY_UPDATED", entity.ProductId, ct);
        }
        return MapReview(entity);
    }

    private static ReviewItemDto MapReview(ReviewEntity r)
    {
        var imgs = r.Images.OrderBy(i => i.SortOrder).Select(i => i.ImageUrl).ToList();
        var maskedPhone = string.IsNullOrWhiteSpace(r.User.Phone) || r.User.Phone.Length < 6
            ? string.Empty
            : string.Concat(r.User.Phone.AsSpan(0, 3), "****", r.User.Phone.AsSpan(r.User.Phone.Length - 3));

        return new ReviewItemDto(
            r.ReviewId,
            r.OrderItemId,
            r.ProductId,
            r.Product.Name,
            r.User.FullName,
            r.User.FullName,
            maskedPhone,
            r.Rating,
            r.Comment,
            r.Reply,
            r.Reply,
            r.RepliedAt?.ToString("O"),
            imgs,
            imgs,
            r.IsVerifiedPurchase,
            r.Status,
            r.CreatedAt.ToString("O"),
            r.UpdatedAt.ToString("O"));
    }
}
