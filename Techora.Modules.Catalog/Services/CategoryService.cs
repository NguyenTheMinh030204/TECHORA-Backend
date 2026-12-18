using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Techora.Infrastructure.Persistence;
using Techora.Infrastructure.Persistence.Entities;
using Techora.Modules.Catalog.Dtos;
using Techora.Shared.Exceptions;

namespace Techora.Modules.Catalog.Services;

public interface ICategoryService
{
    Task<List<CategoryItemDto>> GetTreeAsync(bool includeHidden, CancellationToken ct = default);
    Task<CategoryItemDto> GetByIdAsync(long id, CancellationToken ct = default);
    Task<JsonElement?> GetVariantSchemaAsync(long id, CancellationToken ct = default);
    Task<CategoryItemDto> CreateAsync(CategoryPayloadRequest request, CancellationToken ct = default);
    Task<CategoryItemDto> UpdateAsync(long id, CategoryPayloadRequest request, CancellationToken ct = default);
    Task DeleteAsync(long id, CancellationToken ct = default);
}

public sealed partial class CategoryService : ICategoryService
{
    private readonly TechoraDbContext _db;

    public CategoryService(TechoraDbContext db) => _db = db;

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

    public async Task<CategoryItemDto> GetByIdAsync(long id, CancellationToken ct = default)
    {
        var cat = await _db.Categories.AsNoTracking().Include(c => c.Parent).FirstOrDefaultAsync(c => c.CategoryId == id, ct)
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
        var current = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy danh mục.");

        while (current is not null)
        {
            var schema = ParseJson(current.VariantSchemaJson);
            if (schema.HasValue) return schema;
            if (!current.ParentId.HasValue) break;
            current = await _db.Categories.AsNoTracking().FirstOrDefaultAsync(c => c.CategoryId == current.ParentId.Value, ct);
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
        return await GetByIdAsync(entity.CategoryId, ct);
    }

    public async Task<CategoryItemDto> UpdateAsync(long id, CategoryPayloadRequest request, CancellationToken ct = default)
    {
        var entity = await _db.Categories.FirstOrDefaultAsync(c => c.CategoryId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy danh mục.");

        if (request.ParentId == id)
        {
            throw AppException.BadRequest("Danh mục không thể là danh mục cha của chính nó.");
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
        return await GetByIdAsync(entity.CategoryId, ct);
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
