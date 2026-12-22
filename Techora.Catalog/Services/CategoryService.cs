using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Data;
using Techora.Catalog.Entities;
using Techora.Catalog.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Catalog.Services;

public interface ICategoryService
{
    Task<List<CategoryItemDto>> GetTreeAsync(bool includeHidden, CancellationToken ct = default);
    Task<CategoryItemDto> GetByIdAsync(long id, bool includeHidden = true, CancellationToken ct = default);
    Task<JsonElement?> GetVariantSchemaAsync(long id, CancellationToken ct = default);
    Task<CategoryItemDto> CreateAsync(CategoryPayloadRequest request, CancellationToken ct = default);
    Task<CategoryItemDto> UpdateAsync(long id, CategoryPayloadRequest request, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public sealed partial class CategoryService : ICategoryService
{
    private readonly ICatalogDbContext _db;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;

    public CategoryService(ICatalogDbContext db, IStorefrontRealtimeNotifier? storefrontRealtime = null)
    {
        _db = db;
        _storefrontRealtime = storefrontRealtime;
    }

    public async Task<List<CategoryItemDto>> GetTreeAsync(bool includeHidden, CancellationToken ct = default)
    {
        var all = await _db.Categories.AsNoTracking().OrderBy(c => c.CategoryId).ToListAsync(ct);
        var productCounts = await _db.Products.AsNoTracking()
            .GroupBy(p => p.CategoryId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var filtered = includeHidden ? all : all.Where(c => c.IsVisible).ToList();
        var byId = filtered.ToDictionary(c => c.CategoryId);

        List<CategoryItemDto> BuildChildren(long? parentId, JsonElement? inheritedSchema)
        {
            return filtered
                .Where(c => c.ParentId == parentId)
                .Select(c =>
                {
                    var ownSchema = ParseJson(c.VariantSchemaJson);
                    var effectiveSchema = ownSchema ?? inheritedSchema;
                    var parentName = c.ParentId.HasValue && byId.TryGetValue(c.ParentId.Value, out var p) ? p.Name : null;
                    var children = BuildChildren(c.CategoryId, effectiveSchema);
                    var totalProductCount = productCounts.GetValueOrDefault(c.CategoryId, 0)
                        + children.Sum(child => child.ProductCount);

                    return new CategoryItemDto(
                        c.CategoryId,
                        c.ParentId,
                        parentName,
                        c.Name,
                        c.Slug,
                        c.Description ?? string.Empty,
                        c.IsVisible,
                        totalProductCount,
                        ownSchema,
                        effectiveSchema,
                        children,
                        c.CreatedAt.ToString("O"),
                        c.UpdatedAt.ToString("O"));
                })
                .ToList();
        }

        return BuildChildren(null, null);
    }

    public async Task<CategoryItemDto> GetByIdAsync(long id, bool includeHidden = true, CancellationToken ct = default)
    {
        var query = _db.Categories.AsNoTracking().Include(c => c.Parent).AsQueryable();
        if (!includeHidden)
        {
            query = query.Where(c => c.IsVisible);
        }

        var cat = await query.FirstOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy danh mục.");

        var count = await _db.Products.AsNoTracking().CountAsync(p => p.CategoryId == id, ct);
        var ownSchema = ParseJson(cat.VariantSchemaJson);
        return new CategoryItemDto(
            cat.CategoryId,
            cat.ParentId,
            cat.Parent?.Name,
            cat.Name,
            cat.Slug,
            cat.Description ?? string.Empty,
            cat.IsVisible,
            count,
            ownSchema,
            ownSchema ?? ParseJson(cat.Parent?.VariantSchemaJson),
            [],
            cat.CreatedAt.ToString("O"),
            cat.UpdatedAt.ToString("O"));
    }

    public async Task<JsonElement?> GetVariantSchemaAsync(long id, CancellationToken ct = default)
    {
        var nodes = await _db.Categories
            .AsNoTracking()
            .Select(c => new { c.CategoryId, c.ParentId, c.VariantSchemaJson })
            .ToDictionaryAsync(c => c.CategoryId, ct);

        if (!nodes.TryGetValue(id, out var current))
        {
            throw AppException.NotFound("Không tìm thấy danh mục.");
        }

        var visited = new HashSet<long>();
        while (current is not null && visited.Add(current.CategoryId))
        {
            var schema = ParseJson(current.VariantSchemaJson);
            if (schema.HasValue) return schema;
            if (!current.ParentId.HasValue || !nodes.TryGetValue(current.ParentId.Value, out current))
            {
                break;
            }
        }
        return null;
    }

    public async Task<CategoryItemDto> CreateAsync(CategoryPayloadRequest request, CancellationToken ct = default)
    {
        if (request.ParentId.HasValue && !await _db.Categories.AnyAsync(c => c.CategoryId == request.ParentId.Value, ct))
        {
            throw AppException.BadRequest("Danh mục cha không tồn tại.");
        }

        var slug = Slugify(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await _db.Categories.AnyAsync(c => c.Slug == slug, ct))
        {
            throw AppException.Conflict("Slug danh mục đã tồn tại.");
        }

        var entity = new CategoryEntity
        {
            ParentId = request.ParentId,
            Name = request.Name.Trim(),
            Slug = slug,
            Description = request.Description?.Trim(),
            IsVisible = request.IsVisible ?? true,
            VariantSchemaJson = request.VariantSchema?.GetRawText()
        };

        _db.Categories.Add(entity);
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("CATEGORIES", "CREATED", entity.CategoryId, ct);
        }
        return await GetByIdAsync(entity.CategoryId, includeHidden: true, ct);
    }

    public async Task<CategoryItemDto> UpdateAsync(long id, CategoryPayloadRequest request, CancellationToken ct = default)
    {
        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy danh mục.");

        if (request.ParentId == id)
        {
            throw AppException.BadRequest("Danh mục không thể là danh mục cha của chính nó.");
        }

        if (request.ParentId.HasValue)
        {
            var parentMap = await _db.Categories
                .AsNoTracking()
                .ToDictionaryAsync(c => c.CategoryId, c => c.ParentId, ct);

            if (!parentMap.ContainsKey(request.ParentId.Value))
            {
                throw AppException.BadRequest("Danh mục cha không tồn tại.");
            }

            // Duyệt ngược lên cây cha để chặn vòng lặp đa cấp (A -> B -> A).
            var cursor = (long?)request.ParentId.Value;
            var seen = new HashSet<long>();
            while (cursor.HasValue && seen.Add(cursor.Value))
            {
                if (cursor.Value == id)
                {
                    throw AppException.BadRequest("Không thể chọn danh mục con cháu làm danh mục cha.");
                }
                cursor = parentMap.GetValueOrDefault(cursor.Value);
            }
        }

        var slug = Slugify(string.IsNullOrWhiteSpace(request.Slug) ? request.Name : request.Slug);
        if (await _db.Categories.AnyAsync(c => c.CategoryId != id && c.Slug == slug, ct))
        {
            throw AppException.Conflict("Slug danh mục đã tồn tại.");
        }

        entity.ParentId = request.ParentId;
        entity.Name = request.Name.Trim();
        entity.Slug = slug;
        entity.Description = request.Description?.Trim();
        if (request.IsVisible.HasValue) entity.IsVisible = request.IsVisible.Value;
        if (request.VariantSchema.HasValue) entity.VariantSchemaJson = request.VariantSchema.Value.GetRawText();
        entity.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("CATEGORIES", "UPDATED", entity.CategoryId, ct);
        }
        return await GetByIdAsync(entity.CategoryId, includeHidden: true, ct);
    }

    public async Task DeleteAsync(long id, CancellationToken ct = default)
    {
        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy danh mục.");

        if (await _db.Categories.AnyAsync(c => c.ParentId == id, ct))
        {
            throw AppException.BadRequest("Không thể xóa danh mục đang có danh mục con.");
        }

        if (await _db.Products.AnyAsync(p => p.CategoryId == id, ct))
        {
            throw AppException.BadRequest("Không thể xóa danh mục đang chứa sản phẩm.");
        }

        _db.Categories.Remove(entity);
        await _db.SaveChangesAsync(ct);
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("CATEGORIES", "DELETED", id, ct);
        }
    }

    private static JsonElement? ParseJson(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        try { return JsonDocument.Parse(raw).RootElement.Clone(); } catch { return null; }
    }

    internal static string Slugify(string input)
    {
        var lower = input.Trim().ToLowerInvariant();
        var slug = NonAlphaNumRegex().Replace(lower, "-").Trim('-');
        return string.IsNullOrWhiteSpace(slug) ? Guid.NewGuid().ToString("N")[..8] : slug;
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NonAlphaNumRegex();
}
