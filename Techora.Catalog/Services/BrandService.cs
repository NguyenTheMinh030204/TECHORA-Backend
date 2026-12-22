using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Data;
using Techora.Catalog.Entities;
using Techora.Catalog.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Catalog.Services;

public interface IBrandService
{
    Task<List<BrandItemDto>> GetBrandsAsync(bool includeHidden, long? categoryId, CancellationToken ct = default);
    Task<BrandItemDto> GetByIdAsync(long id, bool includeHidden = true, CancellationToken ct = default);
    Task<BrandItemDto> CreateAsync(BrandPayloadRequest request, CancellationToken ct = default);
    Task<BrandItemDto> UpdateAsync(long id, BrandPayloadRequest request, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
    Task DeleteLogoAsync(long id, CancellationToken ct = default);
}

public sealed class BrandService : IBrandService
{
    private readonly ICatalogDbContext _db;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;

    public BrandService(ICatalogDbContext db, IStorefrontRealtimeNotifier? storefrontRealtime = null)
    {
        _db = db;
        _storefrontRealtime = storefrontRealtime;
    }

    public async Task<List<BrandItemDto>> GetBrandsAsync(bool includeHidden, long? categoryId, CancellationToken ct = default)
    {
        var query = _db.Brands
            .AsNoTracking()
            .Include(b => b.CategoryBrands)
            .AsQueryable();

        if (!includeHidden)
        {
            query = query.Where(b => b.IsVisible);
        }

        if (categoryId.HasValue)
        {
            query = query.Where(b => b.CategoryBrands.Any(cb => cb.CategoryId == categoryId.Value));
        }

        var brands = await query.OrderBy(b => b.Name).ToListAsync(ct);
        var productCounts = await _db.Products.AsNoTracking()
            .GroupBy(p => p.BrandId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return brands.Select(b => new BrandItemDto(
            b.BrandId,
            b.Name,
            b.Slug,
            b.LogoUrl,
            b.Description ?? string.Empty,
            b.IsVisible,
            productCounts.GetValueOrDefault(b.BrandId, 0),
            b.CategoryBrands.Select(cb => cb.CategoryId).OrderBy(x => x).ToList())).ToList();
    }

    public async Task<BrandItemDto> GetByIdAsync(long id, bool includeHidden = true, CancellationToken ct = default)
    {
        var query = _db.Brands.AsNoTracking().Include(x => x.CategoryBrands).AsQueryable();
        if (!includeHidden)
        {
            query = query.Where(x => x.IsVisible);
        }

        var b = await query.FirstOrDefaultAsync(x => x.BrandId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy thương hiệu.");

        var count = await _db.Products.AsNoTracking().CountAsync(p => p.BrandId == id, ct);
        return new BrandItemDto(
            b.BrandId,
            b.Name,
            b.Slug,
            b.LogoUrl,
            b.Description ?? string.Empty,
            b.IsVisible,
            count,
            b.CategoryBrands.Select(cb => cb.CategoryId).OrderBy(x => x).ToList());
    }

    public async Task<BrandItemDto> CreateAsync(BrandPayloadRequest request, CancellationToken ct = default)
    {
        var slug = CategoryService.Slugify(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await _db.Brands.AnyAsync(b => b.Slug == slug, ct))
        {
            throw AppException.Conflict("Slug thương hiệu đã tồn tại.");
        }

        var entity = new BrandEntity
        {
            Name = request.Name.Trim(),
            Slug = slug,
            LogoUrl = request.LogoUrl?.Trim(),
            Description = request.Description?.Trim(),
            IsVisible = request.IsVisible ?? true
        };

        _db.Brands.Add(entity);
        await _db.SaveChangesAsync(ct);

        if (request.CategoryIds is { Count: > 0 })
        {
            var distinctCatIds = request.CategoryIds.Distinct().ToList();
            var existingCount = await _db.Categories.AsNoTracking().CountAsync(c => distinctCatIds.Contains(c.CategoryId), ct);
            if (existingCount != distinctCatIds.Count)
            {
                throw AppException.BadRequest("Một hoặc nhiều danh mục liên kết không tồn tại.");
            }

            foreach (var catId in distinctCatIds)
            {
                _db.CategoryBrands.Add(new CategoryBrandEntity { CategoryId = catId, BrandId = entity.BrandId });
            }
            await _db.SaveChangesAsync(ct);
        }

        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("BRANDS", "CREATED", entity.BrandId, ct);
        }
        return await GetByIdAsync(entity.BrandId, includeHidden: true, ct);
    }

    public async Task<BrandItemDto> UpdateAsync(long id, BrandPayloadRequest request, CancellationToken ct = default)
    {
        var entity = await _db.Brands.Include(b => b.CategoryBrands).FirstOrDefaultAsync(b => b.BrandId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy thương hiệu.");

        var slug = CategoryService.Slugify(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await _db.Brands.AnyAsync(b => b.BrandId != id && b.Slug == slug, ct))
        {
            throw AppException.Conflict("Slug thương hiệu đã tồn tại.");
        }

        entity.Name = request.Name.Trim();
        entity.Slug = slug;
        if (request.LogoUrl is not null) entity.LogoUrl = string.IsNullOrWhiteSpace(request.LogoUrl) ? null : request.LogoUrl.Trim();
        entity.Description = request.Description?.Trim();
        if (request.IsVisible.HasValue) entity.IsVisible = request.IsVisible.Value;
        entity.UpdatedAt = DateTime.UtcNow;

        if (request.CategoryIds is not null)
        {
            var distinctCatIds = request.CategoryIds.Distinct().ToList();
            if (distinctCatIds.Count > 0)
            {
                var existingCount = await _db.Categories.AsNoTracking().CountAsync(c => distinctCatIds.Contains(c.CategoryId), ct);
                if (existingCount != distinctCatIds.Count)
                {
                    throw AppException.BadRequest("Một hoặc nhiều danh mục liên kết không tồn tại.");
                }
            }

            _db.CategoryBrands.RemoveRange(entity.CategoryBrands);
            foreach (var catId in distinctCatIds)
            {
                _db.CategoryBrands.Add(new CategoryBrandEntity { CategoryId = catId, BrandId = entity.BrandId });
            }
        }

        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("BRANDS", "UPDATED", entity.BrandId, ct);
        }
        return await GetByIdAsync(entity.BrandId, includeHidden: true, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var entity = await _db.Brands.FirstOrDefaultAsync(b => b.BrandId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy thương hiệu.");

        if (await _db.Products.AnyAsync(p => p.BrandId == id, ct))
        {
            throw AppException.BadRequest("Không thể xóa thương hiệu đang có sản phẩm.");
        }

        _db.Brands.Remove(entity);
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("BRANDS", "DELETED", id, ct);
        }
    }

    public async Task DeleteLogoAsync(long id, CancellationToken ct = default)
    {
        var entity = await _db.Brands.FirstOrDefaultAsync(b => b.BrandId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy thương hiệu.");

        entity.LogoUrl = null;
        entity.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("BRANDS", "LOGO_DELETED", id, ct);
        }
    }
}
