using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Techora.Catalog.Data;
using Techora.Catalog.Entities;
using Techora.Catalog.DTOs;
using Techora.Shared.Contracts;
using Techora.Shared.Exceptions;

namespace Techora.Catalog.Services;

public interface IProductService
{
    Task<ProductListResponseDto> GetProductsAsync(int page, int limit, string? search, long? brandId, long? categoryId, decimal? minPrice, decimal? maxPrice, int? ram, int? rom, string? sortBy, string? status, bool includeInactive, CancellationToken ct = default);
    Task<List<ProductDto>> GetFeaturedAsync(string type, int limit, CancellationToken ct = default);
    Task<List<ProductDto>> CompareAsync(IEnumerable<long> ids, CancellationToken ct = default);
    Task<ProductDto> GetByIdAsync(long id, bool includeInactive, CancellationToken ct = default);
    Task<List<ProductDto>> GetRelatedAsync(long id, int limit, CancellationToken ct = default);

    Task<ProductDto> CreateAsync(CreateAdminProductRequest request, CancellationToken ct = default);
    Task<ProductDto> UpdateAsync(long id, UpdateAdminProductRequest request, CancellationToken ct = default);
    Task<ProductVariantDto> AddVariantAsync(long productId, CreateProductVariantRequest request, CancellationToken ct = default);
    Task<ProductVariantDto> UpdateVariantAsync(long variantId, UpdateProductVariantRequest request, CancellationToken ct = default);
    Task<ProductDto> UpdateStatusAsync(long id, string status, CancellationToken ct = default);
    Task DeleteImageAsync(long productId, long imageId, CancellationToken ct = default);
}

public sealed class ProductService : IProductService
{
    private readonly ICatalogDbContext _db;
    private readonly IStorefrontRealtimeNotifier? _storefrontRealtime;
    private readonly IAdminRealtimeNotifier? _adminRealtime;
    private readonly IImeiManager? _imeiManager;

    public ProductService(
        ICatalogDbContext db,
        IStorefrontRealtimeNotifier? storefrontRealtime = null,
        IAdminRealtimeNotifier? adminRealtime = null,
        IImeiManager? imeiManager = null)
    {
        _db = db;
        _storefrontRealtime = storefrontRealtime;
        _adminRealtime = adminRealtime;
        _imeiManager = imeiManager;
    }

    public async Task<ProductListResponseDto> GetProductsAsync(
        int page, int limit, string? search, long? brandId, long? categoryId,
        decimal? minPrice, decimal? maxPrice, int? ram, int? rom,
        string? sortBy, string? status, bool includeInactive, CancellationToken ct = default)
    {
        var safePage = Math.Max(1, page);
        var safeLimit = Math.Clamp(limit, 1, 100);

        var query = BaseProductQuery();

        if (!includeInactive)
        {
            query = query.Where(p => p.Status == "ACTIVE" && p.Category.IsVisible && p.Brand.IsVisible);
        }
        else if (!string.IsNullOrWhiteSpace(status) && !status.Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(p => p.Status == normalizedStatus);
        }

        var searchTokens = TokenizeSearch(search);

        if (brandId.HasValue)
        {
            query = query.Where(p => p.BrandId == brandId.Value);
        }

        if (categoryId.HasValue)
        {
            // Gom luôn danh mục con để khi lọc theo danh mục cha vẫn ra đủ sản phẩm bên trong.
            var branchIds = await CollectCategoryBranchIdsAsync(categoryId.Value, ct);
            query = query.Where(p => branchIds.Contains(p.CategoryId));
        }

        if (minPrice.HasValue)
        {
            query = query.Where(p => p.Variants.Any(v => v.SalePrice >= minPrice.Value));
        }

        if (maxPrice.HasValue)
        {
            query = query.Where(p => p.Variants.Any(v => v.SalePrice <= maxPrice.Value));
        }

        if (ram.HasValue)
        {
            query = query.Where(p => p.Variants.Any(v => v.RamGb == ram.Value));
        }

        if (rom.HasValue)
        {
            query = query.Where(p => p.Variants.Any(v => v.RomGb == rom.Value));
        }

        var normalizedSort = string.IsNullOrWhiteSpace(sortBy)
            ? (searchTokens.Length > 0 ? "relevance" : "newest")
            : sortBy.Trim().ToLowerInvariant();

        // Không có từ khóa tìm kiếm -> lọc, sắp xếp và phân trang trực tiếp trên SQL.
        if (searchTokens.Length == 0)
        {
            IOrderedQueryable<ProductEntity> sortedQuery = normalizedSort switch
            {
                "price_asc" => query
                    .OrderBy(p => p.Variants.Where(v => v.IsActive).Select(v => (decimal?)v.SalePrice).Min() ?? 0m)
                    .ThenByDescending(p => p.ProductId),
                "price_desc" => query
                    .OrderByDescending(p => p.Variants.Where(v => v.IsActive).Select(v => (decimal?)v.SalePrice).Min() ?? 0m)
                    .ThenByDescending(p => p.ProductId),
                "best_seller" => query.OrderByDescending(p => p.SoldCount).ThenByDescending(p => p.ProductId),
                "rating" or "rating_desc" => query
                    .OrderByDescending(p => p.Reviews.Where(r => r.Status != "HIDDEN").Select(r => (double?)r.Rating).Average() ?? 0.0)
                    .ThenByDescending(p => p.Reviews.Count(r => r.Status != "HIDDEN")),
                _ => query.OrderByDescending(p => p.ProductId)
            };

            var sqlTotal = await query.CountAsync(ct);
            var sqlTotalPages = (int)Math.Ceiling(sqlTotal / (double)safeLimit);
            var sqlPageRows = await sortedQuery
                .Skip((safePage - 1) * safeLimit)
                .Take(safeLimit)
                .ToListAsync(ct);

            return new ProductListResponseDto(
                sqlPageRows.Select(MapProduct).ToList(),
                sqlTotal,
                new PaginationDto(safePage, safeLimit, sqlTotal, sqlTotalPages));
        }

        var loaded = await query.ToListAsync(ct);

        var normalizedQuery = NormalizeSearchText(search);
        var relevanceScores = new Dictionary<long, int>(loaded.Count);
        var matched = new List<ProductEntity>(loaded.Count);

        foreach (var entity in loaded)
        {
            var score = ComputeSearchRelevanceScore(entity, normalizedQuery, searchTokens);
            if (score > 0)
            {
                relevanceScores[entity.ProductId] = score;
                matched.Add(entity);
            }
        }

        var mapped = matched.Select(MapProduct).ToList();

        mapped = normalizedSort switch
        {
            "relevance" => mapped
                .OrderByDescending(p => relevanceScores.GetValueOrDefault(p.ProductId, 0))
                .ThenByDescending(p => p.SoldCount)
                .ThenByDescending(p => p.ProductId)
                .ToList(),
            "price_asc" => mapped.OrderBy(p => p.MinPrice).ToList(),
            "price_desc" => mapped.OrderByDescending(p => p.MinPrice).ToList(),
            "best_seller" => mapped.OrderByDescending(p => p.SoldCount).ThenByDescending(p => p.ProductId).ToList(),
            "rating" or "rating_desc" => mapped.OrderByDescending(p => p.Rating).ThenByDescending(p => p.ReviewCount).ToList(),
            _ => mapped.OrderByDescending(p => p.ProductId).ToList()
        };

        var total = mapped.Count;
        var totalPages = (int)Math.Ceiling(total / (double)safeLimit);
        var items = mapped.Skip((safePage - 1) * safeLimit).Take(safeLimit).ToList();

        return new ProductListResponseDto(items, total, new PaginationDto(safePage, safeLimit, total, totalPages));
    }

    public async Task<List<ProductDto>> GetFeaturedAsync(string type, int limit, CancellationToken ct = default)
    {
        var safeLimit = Math.Clamp(limit, 1, 50);
        var baseQuery = BaseProductQuery()
            .Where(p => p.Status == "ACTIVE" && p.Category.IsVisible && p.Brand.IsVisible);

        IOrderedQueryable<ProductEntity> ordered = type.Trim().ToUpperInvariant() switch
        {
            "BEST_SELLER" => baseQuery.OrderByDescending(p => p.SoldCount).ThenByDescending(p => p.ProductId),
            "TOP_RATED" => baseQuery
                .OrderByDescending(p => p.Reviews.Where(r => r.Status != "HIDDEN").Select(r => (double?)r.Rating).Average() ?? 0.0)
                .ThenByDescending(p => p.Reviews.Count(r => r.Status != "HIDDEN")),
            _ => baseQuery.OrderByDescending(p => p.ProductId)
        };

        var rows = await ordered.Take(safeLimit).ToListAsync(ct);
        return rows.Select(MapProduct).ToList();
    }

    public async Task<List<ProductDto>> CompareAsync(IEnumerable<long> ids, CancellationToken ct = default)
    {
        var distinctIds = ids.Distinct().Take(4).ToList();
        if (distinctIds.Count == 0) return [];

        var loaded = await BaseProductQuery()
            .Where(p => distinctIds.Contains(p.ProductId))
            .ToListAsync(ct);

        return distinctIds
            .Select(id => loaded.FirstOrDefault(p => p.ProductId == id))
            .Where(p => p is not null)
            .Select(p => MapProduct(p!))
            .ToList();
    }

    public async Task<ProductDto> GetByIdAsync(long id, bool includeInactive, CancellationToken ct = default)
    {
        var entity = await BaseProductQuery().FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");

        if (!includeInactive && entity.Status != "ACTIVE")
        {
            throw AppException.NotFound("Sản phẩm hiện không khả dụng.");
        }

        return MapProduct(entity);
    }

    public async Task<List<ProductDto>> GetRelatedAsync(long id, int limit, CancellationToken ct = default)
    {
        var target = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == id, ct);
        if (target is null) return [];

        var safeLimit = Math.Clamp(limit, 1, 20);
        var related = await BaseProductQuery()
            .Where(p => p.ProductId != id && p.Status == "ACTIVE" && p.CategoryId == target.CategoryId)
            .OrderByDescending(p => p.SoldCount)
            .Take(safeLimit)
            .ToListAsync(ct);

        return related.Select(MapProduct).ToList();
    }

    public async Task<ProductDto> CreateAsync(CreateAdminProductRequest request, CancellationToken ct = default)
    {
        if (!await _db.Categories.AnyAsync(c => c.CategoryId == request.CategoryId, ct))
            throw AppException.BadRequest("Danh mục không tồn tại.");
        if (!await _db.Brands.AnyAsync(b => b.BrandId == request.BrandId, ct))
            throw AppException.BadRequest("Thương hiệu không tồn tại.");

        var skus = request.Variants.Select(v => v.Sku.Trim()).ToList();
        if (skus.Distinct(StringComparer.OrdinalIgnoreCase).Count() != skus.Count)
            throw AppException.BadRequest("Danh sách biến thể chứa mã SKU trùng lặp.");
        if (await _db.ProductVariants.AnyAsync(v => skus.Contains(v.Sku), ct))
            throw AppException.Conflict("Một hoặc nhiều mã SKU đã tồn tại trong hệ thống.");

        var product = new ProductEntity
        {
            CategoryId = request.CategoryId,
            BrandId = request.BrandId,
            Name = request.Name.Trim(),
            Description = request.Description?.Trim(),
            WarrantyPolicy = request.WarrantyPolicy?.Trim(),
            Status = string.IsNullOrWhiteSpace(request.Status) ? "ACTIVE" : request.Status.Trim().ToUpperInvariant(),
            TrackImei = request.TrackImei
        };

        if (request.Images is { Count: > 0 })
        {
            foreach (var img in request.Images)
            {
                product.Images.Add(new ProductImageEntity
                {
                    ImageUrl = img.ImageUrl.Trim(),
                    ObjectKey = img.ObjectKey?.Trim(),
                    IsPrimary = img.IsPrimary,
                    SortOrder = img.SortOrder
                });
            }
        }

        if (request.Specs is { Count: > 0 })
        {
            var idx = 0;
            foreach (var spec in request.Specs)
            {
                product.Specs.Add(new ProductSpecEntity
                {
                    GroupName = spec.GroupName.Trim(),
                    SpecName = spec.SpecName.Trim(),
                    SpecValue = spec.SpecValue.Trim(),
                    SortOrder = spec.SortOrder ?? idx++
                });
            }
        }

        var variantPairs = new List<(CreateProductVariantRequest Req, ProductVariantEntity Entity)>();
        foreach (var v in request.Variants)
        {
            var salePrice = v.SalePrice ?? v.ListPrice;
            var entity = new ProductVariantEntity
            {
                Sku = v.Sku.Trim(),
                Color = v.Color?.Trim(),
                RamGb = v.RamGb,
                RomGb = v.RomGb,
                ConnectionType = v.ConnectionType?.Trim(),
                AttributesJson = v.Attributes?.GetRawText(),
                ListPrice = v.ListPrice,
                SalePrice = salePrice,
                CompareAtPrice = v.CompareAtPrice ?? v.ListPrice,
                ImageUrl = v.ImageUrl?.Trim(),
                IsActive = true,
                Inventory = new InventoryEntity
                {
                    OnHandQty = Math.Max(0, v.InitialOnHandQty),
                    ReservedQty = 0,
                    MinThreshold = v.MinThreshold ?? 5
                }
            };
            product.Variants.Add(entity);
            variantPairs.Add((v, entity));
        }

        _db.Products.Add(product);
        await _db.SaveChangesAsync(ct);

        if (request.TrackImei && _imeiManager is not null)
        {
            var hasRegisteredImei = false;
            foreach (var (reqVariant, entity) in variantPairs)
            {
                if (reqVariant.InitialOnHandQty > 0)
                {
                    await _imeiManager.RegisterVariantImeisAsync(
                        entity.VariantId,
                        reqVariant.InitialOnHandQty,
                        reqVariant.ImeiCodes,
                        reqVariant.AutoGenerateImei ?? true,
                        null,
                        $"Khởi tạo tồn kho sản phẩm {product.Name}",
                        ct);
                    hasRegisteredImei = true;
                }
            }
            if (hasRegisteredImei)
            {
                await _db.SaveChangesAsync(ct);
            }
        }

        await NotifyProductAsync("CREATED", product.ProductId, ct);
        return await GetByIdAsync(product.ProductId, includeInactive: true, ct);
    }

    public async Task<ProductDto> UpdateAsync(long id, UpdateAdminProductRequest request, CancellationToken ct = default)
    {
        var product = await _db.Products
            .Include(p => p.Specs)
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");

        if (!string.IsNullOrWhiteSpace(request.Name)) product.Name = request.Name.Trim();
        if (request.CategoryId.HasValue)
        {
            if (!await _db.Categories.AsNoTracking().AnyAsync(c => c.CategoryId == request.CategoryId.Value, ct))
            {
                throw AppException.BadRequest("Danh mục không tồn tại.");
            }
            product.CategoryId = request.CategoryId.Value;
        }
        if (request.BrandId.HasValue)
        {
            if (!await _db.Brands.AsNoTracking().AnyAsync(b => b.BrandId == request.BrandId.Value, ct))
            {
                throw AppException.BadRequest("Thương hiệu không tồn tại.");
            }
            product.BrandId = request.BrandId.Value;
        }
        if (request.Description is not null) product.Description = request.Description.Trim();
        if (request.WarrantyPolicy is not null) product.WarrantyPolicy = request.WarrantyPolicy.Trim();
        if (request.TrackImei.HasValue) product.TrackImei = request.TrackImei.Value;

        if (request.Specs is not null)
        {
            _db.ProductSpecs.RemoveRange(product.Specs);
            var idx = 0;
            foreach (var s in request.Specs)
            {
                product.Specs.Add(new ProductSpecEntity
                {
                    ProductId = id,
                    GroupName = s.GroupName.Trim(),
                    SpecName = s.SpecName.Trim(),
                    SpecValue = s.SpecValue.Trim(),
                    SortOrder = s.SortOrder ?? idx++
                });
            }
        }

        if (request.Images is not null)
        {
            _db.ProductImages.RemoveRange(product.Images);
            foreach (var img in request.Images)
            {
                product.Images.Add(new ProductImageEntity
                {
                    ProductId = id,
                    ImageUrl = img.ImageUrl.Trim(),
                    ObjectKey = img.ObjectKey?.Trim(),
                    IsPrimary = img.IsPrimary,
                    SortOrder = img.SortOrder
                });
            }
        }

        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        await NotifyProductAsync("UPDATED", id, ct);
        return await GetByIdAsync(id, includeInactive: true, ct);
    }

    public async Task<ProductVariantDto> AddVariantAsync(long productId, CreateProductVariantRequest request, CancellationToken ct = default)
    {
        var product = await _db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.ProductId == productId, ct)
            ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");

        var sku = request.Sku.Trim();
        if (await _db.ProductVariants.AnyAsync(v => v.Sku == sku, ct))
            throw AppException.Conflict("Mã SKU đã tồn tại.");

        var variant = new ProductVariantEntity
        {
            ProductId = productId,
            Sku = sku,
            Color = request.Color?.Trim(),
            RamGb = request.RamGb,
            RomGb = request.RomGb,
            ConnectionType = request.ConnectionType?.Trim(),
            AttributesJson = request.Attributes?.GetRawText(),
            ListPrice = request.ListPrice,
            SalePrice = request.SalePrice ?? request.ListPrice,
            CompareAtPrice = request.CompareAtPrice ?? request.ListPrice,
            ImageUrl = request.ImageUrl?.Trim(),
            IsActive = true,
            Inventory = new InventoryEntity
            {
                OnHandQty = Math.Max(0, request.InitialOnHandQty),
                ReservedQty = 0,
                MinThreshold = request.MinThreshold ?? 5
            }
        };

        _db.ProductVariants.Add(variant);
        await _db.SaveChangesAsync(ct);

        if (product.TrackImei && request.InitialOnHandQty > 0 && _imeiManager is not null)
        {
            await _imeiManager.RegisterVariantImeisAsync(
                variant.VariantId,
                request.InitialOnHandQty,
                request.ImeiCodes,
                request.AutoGenerateImei ?? true,
                null,
                $"Khởi tạo tồn kho biến thể {variant.Sku}",
                ct);
            await _db.SaveChangesAsync(ct);
        }

        await NotifyProductAsync("VARIANT_ADDED", productId, ct);
        return MapVariant(variant);
    }

    public async Task<ProductVariantDto> UpdateVariantAsync(long variantId, UpdateProductVariantRequest request, CancellationToken ct = default)
    {
        var variant = await _db.ProductVariants.Include(v => v.Inventory).FirstOrDefaultAsync(v => v.VariantId == variantId, ct)
            ?? throw AppException.NotFound("Không tìm thấy biến thể sản phẩm.");

        if (!string.IsNullOrWhiteSpace(request.Sku))
        {
            var sku = request.Sku.Trim();
            if (await _db.ProductVariants.AnyAsync(v => v.VariantId != variantId && v.Sku == sku, ct))
                throw AppException.Conflict("Mã SKU đã tồn tại.");
            variant.Sku = sku;
        }

        if (request.Color is not null) variant.Color = request.Color.Trim();
        if (request.RamGb.HasValue) variant.RamGb = request.RamGb;
        if (request.RomGb.HasValue) variant.RomGb = request.RomGb;
        if (request.ConnectionType is not null) variant.ConnectionType = request.ConnectionType.Trim();
        if (request.Attributes.HasValue) variant.AttributesJson = request.Attributes.Value.GetRawText();
        if (request.ListPrice.HasValue) variant.ListPrice = request.ListPrice.Value;
        if (request.SalePrice.HasValue) variant.SalePrice = request.SalePrice.Value;
        if (request.CompareAtPrice.HasValue) variant.CompareAtPrice = request.CompareAtPrice.Value;
        if (request.ImageUrl is not null) variant.ImageUrl = request.ImageUrl.Trim();
        if (request.IsActive.HasValue) variant.IsActive = request.IsActive.Value;
        variant.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(ct);
        await NotifyProductAsync("VARIANT_UPDATED", variant.ProductId, ct);
        return MapVariant(variant);
    }

    public async Task<ProductDto> UpdateStatusAsync(long id, string status, CancellationToken ct = default)
    {
        var product = await _db.Products.FirstOrDefaultAsync(p => p.ProductId == id, ct)
            ?? throw AppException.NotFound("Không tìm thấy sản phẩm.");

        var normalized = status.Trim().ToUpperInvariant();
        if (normalized is not ("ACTIVE" or "INACTIVE" or "OUT_OF_STOCK"))
            throw AppException.BadRequest("Trạng thái sản phẩm không hợp lệ.");

        product.Status = normalized;
        product.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        await NotifyProductAsync("STATUS_UPDATED", id, ct);
        return await GetByIdAsync(id, includeInactive: true, ct);
    }

    private async Task NotifyProductAsync(string action, long productId, CancellationToken ct)
    {
        if (_storefrontRealtime is not null)
        {
            await _storefrontRealtime.NotifyCatalogUpdatedAsync("PRODUCTS", action, productId, ct);
        }
        _adminRealtime?.Publish("PRODUCTS", action, productId.ToString(), $"Sản phẩm #{productId} vừa được cập nhật.");
    }

    public async Task DeleteImageAsync(long productId, long imageId, CancellationToken ct = default)
    {
        var img = await _db.ProductImages.FirstOrDefaultAsync(i => i.ProductId == productId && i.ImageId == imageId, ct)
            ?? throw AppException.NotFound("Không tìm thấy ảnh sản phẩm.");

        _db.ProductImages.Remove(img);
        await _db.SaveChangesAsync(ct);
    }

    private IQueryable<ProductEntity> BaseProductQuery() =>
        _db.Products
            .AsNoTracking()
            .AsSplitQuery()
            .Include(p => p.Brand)
            .Include(p => p.Category).ThenInclude(c => c.Parent)
            .Include(p => p.Images)
            .Include(p => p.Specs)
            .Include(p => p.Variants).ThenInclude(v => v.Inventory)
            .Include(p => p.Reviews);

    private async Task<HashSet<long>> CollectCategoryBranchIdsAsync(long rootId, CancellationToken ct)
    {
        var all = await _db.Categories.AsNoTracking().Select(c => new { c.CategoryId, c.ParentId }).ToListAsync(ct);
        var result = new HashSet<long> { rootId };
        var queue = new Queue<long>();
        queue.Enqueue(rootId);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var child in all.Where(c => c.ParentId == current))
            {
                if (result.Add(child.CategoryId)) queue.Enqueue(child.CategoryId);
            }
        }
        return result;
    }

    private static ProductDto MapProduct(ProductEntity p)
    {
        var images = p.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.SortOrder).ThenBy(i => i.ImageId)
            .Select(i => new ProductImageDto(i.ImageId, i.ImageUrl, i.IsPrimary, i.SortOrder, i.ObjectKey)).ToList();

        var variants = p.Variants.OrderBy(v => v.VariantId).Select(MapVariant).ToList();
        var specGroups = p.Specs.OrderBy(s => s.SortOrder).ThenBy(s => s.SpecId)
            .GroupBy(s => s.GroupName)
            .Select(g => new ProductSpecGroupDto(
                g.Key,
                g.Select(s => new ProductSpecItemDto(s.SpecId, s.SpecName, s.SpecName, s.SpecValue, s.SpecValue, s.SortOrder)).ToList()))
            .ToList();

        var visibleReviews = p.Reviews.Where(r => r.Status != "HIDDEN").ToList();
        var avgRating = visibleReviews.Count > 0 ? Math.Round(visibleReviews.Average(r => r.Rating), 1) : 0.0;
        var activeVariants = variants.Where(v => v.IsActive).ToList();
        var priceSource = activeVariants.Count > 0 ? activeVariants : variants;
        var minPrice = priceSource.Count > 0 ? priceSource.Min(v => v.SalePrice) : 0m;
        var maxPrice = priceSource.Count > 0 ? priceSource.Max(v => v.ListPrice) : 0m;
        var primaryImage = images.FirstOrDefault()?.ImageUrl ?? priceSource.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v.ImageUrl))?.ImageUrl;
        var colors = priceSource.Select(v => v.Color).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().Select(c => c!).ToList();

        return new ProductDto(
            p.ProductId,
            p.Name,
            p.BrandId,
            p.Brand.Name,
            new BrandRefDto(p.BrandId, p.Brand.Name, p.Brand.LogoUrl),
            p.CategoryId,
            p.Category.Name,
            new CategoryRefDto(p.CategoryId, p.Category.Name, p.Category.IsVisible, p.Category.ParentId, p.Category.Parent?.Name),
            primaryImage,
            primaryImage,
            images,
            specGroups,
            variants,
            colors,
            minPrice,
            maxPrice,
            maxPrice,
            minPrice,
            avgRating,
            visibleReviews.Count,
            p.Description,
            p.WarrantyPolicy,
            p.Status,
            p.Status == "ACTIVE" && activeVariants.Any(v => v.AvailableQty > 0),
            p.SoldCount,
            p.CreatedAt.ToString("O"),
            p.UpdatedAt.ToString("O"),
            p.TrackImei);
    }

    private static ProductVariantDto MapVariant(ProductVariantEntity v)
    {
        var onHand = v.Inventory?.OnHandQty ?? 0;
        var reserved = v.Inventory?.ReservedQty ?? 0;
        var available = Math.Max(0, onHand - reserved);
        var parts = new[]
        {
            v.RamGb.HasValue ? $"{v.RamGb}GB" : null,
            v.RomGb.HasValue ? (v.RomGb >= 1024 ? "1TB" : $"{v.RomGb}GB") : null,
            v.Color
        }.Where(s => !string.IsNullOrWhiteSpace(s));
        var name = string.Join(" / ", parts);
        if (string.IsNullOrWhiteSpace(name)) name = v.Sku;

        JsonElement? attrs = null;
        if (!string.IsNullOrWhiteSpace(v.AttributesJson))
        {
            try { attrs = JsonDocument.Parse(v.AttributesJson).RootElement.Clone(); } catch { /* ignore */ }
        }

        return new ProductVariantDto(
            v.VariantId,
            v.Sku,
            name,
            v.Color,
            v.RamGb,
            v.RomGb,
            v.ConnectionType,
            attrs,
            v.ListPrice,
            v.SalePrice,
            v.CompareAtPrice ?? v.ListPrice,
            available,
            onHand,
            reserved,
            v.ImageUrl,
            v.IsActive,
            v.IsActive ? "ACTIVE" : "INACTIVE");
    }

    private static string NormalizeSearchText(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var decomposed = input.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;

            sb.Append(ch switch
            {
                'đ' or 'Đ' => 'd',
                _ => char.ToLowerInvariant(ch)
            });
        }

        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string[] TokenizeSearch(string? input)
    {
        var normalized = NormalizeSearchText(input);
        if (string.IsNullOrEmpty(normalized)) return [];

        return normalized
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.Ordinal)
            .Take(8)
            .ToArray();
    }

    private static readonly Dictionary<string, string[]> SearchSynonyms = new(StringComparer.Ordinal)
    {
        ["chuot"] = ["mouse"],
        ["mouse"] = ["chuot"],
        ["phim"] = ["keyboard"],
        ["keyboard"] = ["ban phim", "phim"],
        ["man"] = ["monitor"],
        ["monitor"] = ["man hinh"],
        ["sac"] = ["charger", "adapter"],
        ["charger"] = ["sac"],
        ["loa"] = ["speaker"],
        ["speaker"] = ["loa"]
    };

    private static int ComputeSearchRelevanceScore(ProductEntity p, string normalizedQuery, string[] tokens)
    {
        var name = NormalizeSearchText(p.Name);
        var brand = NormalizeSearchText(p.Brand?.Name);
        var category = NormalizeSearchText(p.Category?.Name);
        var parentCategory = NormalizeSearchText(p.Category?.Parent?.Name);
        var skus = p.Variants.Select(v => NormalizeSearchText(v.Sku)).Where(s => s.Length > 0).ToArray();

        // Support phrase-level synonyms (e.g. "ban phim" <-> "keyboard", "man hinh" <-> "monitor").
        var expandedFullQueryMatch =
            (normalizedQuery == "ban phim" && (name.Contains("keyboard", StringComparison.Ordinal) || category.Contains("keyboard", StringComparison.Ordinal)))
            || (normalizedQuery == "man hinh" && (name.Contains("monitor", StringComparison.Ordinal) || category.Contains("monitor", StringComparison.Ordinal)))
            || (normalizedQuery == "chuot" && (name.Contains("mouse", StringComparison.Ordinal) || category.Contains("mouse", StringComparison.Ordinal)));

        var isCompoundCategory = !string.IsNullOrEmpty(p.Category?.Name)
            && (p.Category.Name.Contains('&') || p.Category.Name.Contains('/') || p.Category.Name.Contains(','));
        var matchedDirectField = false;
        var score = 0;

        foreach (var tok in tokens)
        {
            var tokenScore = 0;
            if (skus.Any(s => s == tok)) { tokenScore += 120; matchedDirectField = true; }
            else if (skus.Any(s => s.Contains(tok, StringComparison.Ordinal))) { tokenScore += 40; matchedDirectField = true; }

            if (name.Contains(tok, StringComparison.Ordinal)) { tokenScore += 30; matchedDirectField = true; }
            if (brand.Contains(tok, StringComparison.Ordinal)) { tokenScore += 20; matchedDirectField = true; }
            if (category.Contains(tok, StringComparison.Ordinal) || parentCategory.Contains(tok, StringComparison.Ordinal))
                tokenScore += 15;

            if (tokenScore == 0 && SearchSynonyms.TryGetValue(tok, out var syns))
            {
                if (syns.Any(syn => name.Contains(syn, StringComparison.Ordinal)))
                {
                    tokenScore += 20;
                    matchedDirectField = true;
                }
                else if (!isCompoundCategory && syns.Any(syn =>
                    category.Contains(syn, StringComparison.Ordinal)
                    || parentCategory.Contains(syn, StringComparison.Ordinal)))
                {
                    tokenScore += 15;
                }
            }

            if (tokenScore == 0)
            {
                if (expandedFullQueryMatch)
                {
                    tokenScore += 20;
                    matchedDirectField = true;
                }
                else
                {
                    return 0;
                }
            }
            score += tokenScore;
        }

        // Prevent false positives in compound categories (e.g. "Chuột & Bàn phím" matching a mouse when searching "bàn phím").
        if (isCompoundCategory && !matchedDirectField && !parentCategory.Contains(normalizedQuery, StringComparison.Ordinal))
        {
            return 0;
        }

        if (normalizedQuery.Length > 0)
        {
            if (name.Contains(normalizedQuery, StringComparison.Ordinal)) score += 100;
            if (name.StartsWith(normalizedQuery, StringComparison.Ordinal)) score += 50;
        }

        if (p.Variants.Any(v => (v.Inventory?.OnHandQty ?? 0) - (v.Inventory?.ReservedQty ?? 0) > 0))
            score += 5;

        return score;
    }
}
