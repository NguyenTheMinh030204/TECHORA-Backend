using Techora.Catalog.Entities;
using Techora.Identity.Entities;
using Microsoft.EntityFrameworkCore;
using Techora.Commerce.Data;
using Techora.Commerce.Entities;
using Techora.Commerce.DTOs;
using Techora.Shared.Exceptions;

namespace Techora.Commerce.Services;

public interface ICartService
{
    Task<CartResponseDto> GetCartAsync(long userId, CancellationToken ct);
    Task<CartItemAddResponseDto> AddItemAsync(long userId, CartItemAddRequest request, CancellationToken ct);
    Task<CartItemUpdateResponseDto> UpdateItemQuantityAsync(long userId, long itemId, CartItemUpdateRequest request, CancellationToken ct);
    Task<CartItemDeleteResponseDto> RemoveItemAsync(long userId, long itemId, CancellationToken ct);
    Task ClearCartAsync(long userId, CancellationToken ct);
    Task<CartSyncResponseDto> SyncCartAsync(long userId, CartSyncRequest request, CancellationToken ct);
}

public sealed class CartService : ICartService
{
    private readonly ICommerceDbContext _db;

    public CartService(ICommerceDbContext db) => _db = db;

    public async Task<CartResponseDto> GetCartAsync(long userId, CancellationToken ct)
    {
        var cart = await _db.Carts
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);

        if (cart is null)
        {
            return new CartResponseDto(null, userId, [], 0, 0m, null);
        }

        var items = await LoadCartItemsWithDetailsAsync(cart.CartId, ct);
        if (items.Count == 0)
        {
            return new CartResponseDto(cart.CartId, userId, [], 0, 0m, cart.UpdatedAt);
        }

        var variantIds = items.Select(i => i.VariantId).Distinct().ToList();
        var productIds = items.Select(i => i.Variant.ProductId).Distinct().ToList();

        var inventoryMap = await _db.Inventories
            .AsNoTracking()
            .Where(i => variantIds.Contains(i.VariantId))
            .ToDictionaryAsync(i => i.VariantId, ct);

        var promoMap = await GetActivePromoPricesAsync(variantIds, ct);

        var primaryImageMap = await _db.ProductImages
            .AsNoTracking()
            .Where(img => productIds.Contains(img.ProductId) && img.IsPrimary)
            .GroupBy(img => img.ProductId)
            .Select(g => new { ProductId = g.Key, Url = g.OrderBy(x => x.SortOrder).Select(x => x.ImageUrl).FirstOrDefault() })
            .ToDictionaryAsync(x => x.ProductId, x => x.Url, ct);

        var categoryVisibilityCache = await LoadCategoryVisibilityMapAsync(ct);

        var itemDtos = new List<CartItemResponseDto>(items.Count);
        var totalQty = 0;
        var subtotal = 0m;

        foreach (var item in items)
        {
            var variant = item.Variant;
            var product = variant.Product;

            var availableStock = inventoryMap.TryGetValue(variant.VariantId, out var inv) ? inv.AvailableQty : 0;
            var isAvailable = IsVariantEffectivelyVisible(variant, categoryVisibilityCache);
            var inStock = availableStock >= item.Quantity;

            var (listPrice, currentPrice, isFlashSale) = ResolvePrice(variant, promoMap);
            var lineTotal = currentPrice * item.Quantity;

            subtotal += lineTotal;
            totalQty += item.Quantity;

            var imageUrl = !string.IsNullOrWhiteSpace(variant.ImageUrl)
                ? variant.ImageUrl
                : (primaryImageMap.TryGetValue(product.ProductId, out var prodImg) ? prodImg : null);

            itemDtos.Add(new CartItemResponseDto(
                item.CartItemId,
                variant.VariantId,
                product.ProductId,
                product.Name,
                variant.Sku,
                variant.Color ?? string.Empty,
                variant.RamGb,
                variant.RomGb,
                imageUrl,
                listPrice,
                currentPrice,
                isFlashSale,
                item.Quantity,
                lineTotal,
                availableStock,
                inStock,
                isAvailable,
                isAvailable ? null : "Sản phẩm hoặc danh mục hiện tạm ẩn / ngừng kinh doanh.",
                item.CreatedAt));
        }

        return new CartResponseDto(cart.CartId, userId, itemDtos, totalQty, subtotal, cart.UpdatedAt);
    }

    public async Task<CartItemAddResponseDto> AddItemAsync(long userId, CartItemAddRequest request, CancellationToken ct)
    {
        if (request.VariantId is null or <= 0)
        {
            throw AppException.BadRequest("Mã biến thể (variantId) không hợp lệ.", "INVALID_REQUEST");
        }

        var variant = await _db.ProductVariants
            .Include(v => v.Product)
            .FirstOrDefaultAsync(v => v.VariantId == request.VariantId.Value, ct)
            ?? throw AppException.NotFound("Không tìm thấy biến thể sản phẩm.", "VARIANT_NOT_FOUND");

        var categoryVisibility = await LoadCategoryVisibilityMapAsync(ct);
        ValidateVariantActiveForAdd(variant, categoryVisibility);

        var requestedQty = request.Quantity is > 0 ? request.Quantity.Value : 1;
        var availableStock = await GetAvailableStockAsync(variant.VariantId, ct);

        var cart = await GetOrCreateCartAsync(userId, ct);
        var existing = await _db.CartItems
            .FirstOrDefaultAsync(ci => ci.CartId == cart.CartId && ci.VariantId == variant.VariantId, ct);

        var targetQty = (existing?.Quantity ?? 0) + requestedQty;
        if (targetQty > availableStock)
        {
            throw AppException.BadRequest(
                $"Sản phẩm hiện chỉ còn {availableStock} máy, không đủ số lượng yêu cầu",
                "INSUFFICIENT_STOCK");
        }

        var now = DateTime.UtcNow;
        if (existing is not null)
        {
            existing.Quantity = targetQty;
            existing.UpdatedAt = now;
        }
        else
        {
            existing = new CartItemEntity
            {
                CartId = cart.CartId,
                VariantId = variant.VariantId,
                Quantity = targetQty,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.CartItems.Add(existing);
        }

        cart.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var totalCartItems = await _db.CartItems
            .AsNoTracking()
            .Where(ci => ci.CartId == cart.CartId)
            .SumAsync(ci => ci.Quantity, ct);

        return new CartItemAddResponseDto(existing.CartItemId, variant.VariantId, existing.Quantity, totalCartItems);
    }

    public async Task<CartItemUpdateResponseDto> UpdateItemQuantityAsync(
        long userId, long itemId, CartItemUpdateRequest request, CancellationToken ct)
    {
        var item = await GetOwnedCartItemAsync(itemId, userId, ct);
        var requestedQty = request.Quantity ?? 0;
        var now = DateTime.UtcNow;

        if (requestedQty <= 0)
        {
            var cartId = item.CartId;
            var variantId = item.VariantId;
            _db.CartItems.Remove(item);
            item.Cart.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);

            var remainingSubtotal = await CalculateCartSubtotalAsync(cartId, ct);
            return new CartItemUpdateResponseDto(itemId, variantId, 0, 0m, remainingSubtotal);
        }

        var categoryVisibility = await LoadCategoryVisibilityMapAsync(ct);
        ValidateVariantActiveForAdd(item.Variant, categoryVisibility);

        var availableStock = await GetAvailableStockAsync(item.VariantId, ct);
        if (requestedQty > availableStock)
        {
            throw AppException.BadRequest(
                $"Kho hàng chỉ còn tối đa {availableStock} thiết bị khả dụng.",
                "INSUFFICIENT_STOCK");
        }

        item.Quantity = requestedQty;
        item.UpdatedAt = now;
        item.Cart.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var currentItems = await LoadCartItemsWithDetailsAsync(item.CartId, ct);
        var promoMap = await GetActivePromoPricesAsync(currentItems.Select(i => i.VariantId).Distinct().ToList(), ct);

        var (_, itemPrice, _) = ResolvePrice(item.Variant, promoMap);
        var lineTotal = itemPrice * item.Quantity;
        var newSubtotal = currentItems.Sum(ci => ResolvePrice(ci.Variant, promoMap).CurrentPrice * ci.Quantity);

        return new CartItemUpdateResponseDto(itemId, item.VariantId, item.Quantity, lineTotal, newSubtotal);
    }

    public async Task<CartItemDeleteResponseDto> RemoveItemAsync(long userId, long itemId, CancellationToken ct)
    {
        var item = await GetOwnedCartItemAsync(itemId, userId, ct);
        var cartId = item.CartId;

        _db.CartItems.Remove(item);
        item.Cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);

        var remaining = await LoadCartItemsWithDetailsAsync(cartId, ct);
        var promoMap = await GetActivePromoPricesAsync(remaining.Select(i => i.VariantId).Distinct().ToList(), ct);
        var newSubtotal = remaining.Sum(ci => ResolvePrice(ci.Variant, promoMap).CurrentPrice * ci.Quantity);

        return new CartItemDeleteResponseDto(itemId, remaining.Count, newSubtotal);
    }

    public async Task ClearCartAsync(long userId, CancellationToken ct)
    {
        var cart = await _db.Carts
            .Include(c => c.Items)
            .FirstOrDefaultAsync(c => c.UserId == userId, ct);

        if (cart is null) return;

        if (cart.Items.Count > 0)
        {
            _db.CartItems.RemoveRange(cart.Items);
        }

        cart.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
    }

    public async Task<CartSyncResponseDto> SyncCartAsync(long userId, CartSyncRequest request, CancellationToken ct)
    {
        var rawItems = request.ResolveItems();
        if (rawItems.Count > 50)
        {
            throw AppException.BadRequest("Tối đa đồng bộ 50 sản phẩm một lần", "VALIDATION_ERROR");
        }

        var cart = await GetOrCreateCartAsync(userId, ct);
        var validGuestItems = rawItems
            .Where(g => g.VariantId is > 0 && g.Quantity is > 0)
            .ToList();

        var syncedCount = 0;
        var skippedItems = new List<CartSkippedItemDto>();
        var now = DateTime.UtcNow;

        if (validGuestItems.Count > 0)
        {
            var guestVariantIds = validGuestItems.Select(g => g.VariantId!.Value).Distinct().ToList();

            var variantMap = await _db.ProductVariants
                .Include(v => v.Product)
                .Where(v => guestVariantIds.Contains(v.VariantId))
                .ToDictionaryAsync(v => v.VariantId, ct);

            var inventoryMap = await _db.Inventories
                .AsNoTracking()
                .Where(i => guestVariantIds.Contains(i.VariantId))
                .ToDictionaryAsync(i => i.VariantId, ct);

            var existingMap = await _db.CartItems
                .Where(ci => ci.CartId == cart.CartId)
                .ToDictionaryAsync(ci => ci.VariantId, ct);

            var categoryVisibility = await LoadCategoryVisibilityMapAsync(ct);

            foreach (var guest in validGuestItems)
            {
                var varId = guest.VariantId!.Value;
                var reqQty = guest.Quantity!.Value;

                if (!variantMap.TryGetValue(varId, out var variant))
                {
                    skippedItems.Add(new CartSkippedItemDto(varId, reqQty, "Biến thể sản phẩm không tồn tại"));
                    continue;
                }

                if (!IsVariantEffectivelyVisible(variant, categoryVisibility))
                {
                    skippedItems.Add(new CartSkippedItemDto(varId, reqQty, "Sản phẩm đã ngừng kinh doanh hoặc tạm ẩn"));
                    continue;
                }

                var availableStock = inventoryMap.TryGetValue(varId, out var inv) ? inv.AvailableQty : 0;
                if (availableStock <= 0)
                {
                    skippedItems.Add(new CartSkippedItemDto(varId, reqQty, "Sản phẩm đã hết hàng trong kho"));
                    continue;
                }

                if (existingMap.TryGetValue(varId, out var existing))
                {
                    var targetQty = Math.Max(existing.Quantity, reqQty);
                    existing.Quantity = Math.Min(targetQty, availableStock);
                    existing.UpdatedAt = now;
                }
                else
                {
                    var newItem = new CartItemEntity
                    {
                        CartId = cart.CartId,
                        VariantId = varId,
                        Quantity = Math.Min(reqQty, availableStock),
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _db.CartItems.Add(newItem);
                    existingMap[varId] = newItem;
                }

                syncedCount++;
            }
        }

        cart.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var currentItems = await LoadCartItemsWithDetailsAsync(cart.CartId, ct);
        var totalItems = currentItems.Sum(ci => ci.Quantity);
        var promoMap = await GetActivePromoPricesAsync(currentItems.Select(i => i.VariantId).Distinct().ToList(), ct);
        var subtotal = currentItems.Sum(ci => ResolvePrice(ci.Variant, promoMap).CurrentPrice * ci.Quantity);

        return new CartSyncResponseDto(cart.CartId, totalItems, syncedCount, subtotal, skippedItems);
    }

    private async Task<CartEntity> GetOrCreateCartAsync(long userId, CancellationToken ct)
    {
        var cart = await _db.Carts.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (cart is not null) return cart;

        var now = DateTime.UtcNow;
        cart = new CartEntity { UserId = userId, CreatedAt = now, UpdatedAt = now };
        _db.Carts.Add(cart);
        try
        {
            await _db.SaveChangesAsync(ct);
            return cart;
        }
        catch (DbUpdateException)
        {
            _db.Entry(cart).State = EntityState.Detached;
            return await _db.Carts.FirstOrDefaultAsync(c => c.UserId == userId, ct)
                ?? throw AppException.BadRequest("Không thể khởi tạo giỏ hàng", "CART_INIT_FAILED");
        }
    }

    private async Task<CartItemEntity> GetOwnedCartItemAsync(long itemId, long userId, CancellationToken ct)
    {
        var item = await _db.CartItems
            .Include(ci => ci.Cart)
            .Include(ci => ci.Variant)
                .ThenInclude(v => v.Product)
            .FirstOrDefaultAsync(ci => ci.CartItemId == itemId, ct);

        if (item is null || item.Cart.UserId != userId)
        {
            throw AppException.NotFound("Không tìm thấy sản phẩm trong giỏ hàng.", "CART_ITEM_NOT_FOUND");
        }

        return item;
    }

    private async Task<List<CartItemEntity>> LoadCartItemsWithDetailsAsync(long cartId, CancellationToken ct) =>
        await _db.CartItems
            .AsNoTracking()
            .Include(ci => ci.Variant)
                .ThenInclude(v => v.Product)
            .Where(ci => ci.CartId == cartId)
            .OrderByDescending(ci => ci.CreatedAt)
            .ThenByDescending(ci => ci.CartItemId)
            .ToListAsync(ct);

    private async Task<int> GetAvailableStockAsync(long variantId, CancellationToken ct)
    {
        var inv = await _db.Inventories.AsNoTracking().FirstOrDefaultAsync(i => i.VariantId == variantId, ct);
        return inv?.AvailableQty ?? 0;
    }

    private async Task<Dictionary<long, decimal>> GetActivePromoPricesAsync(List<long> variantIds, CancellationToken ct)
    {
        if (variantIds.Count == 0) return [];
        var now = DateTime.UtcNow;

        var rows = await _db.PromotionVariants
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

        var map = new Dictionary<long, decimal>();
        foreach (var row in rows)
        {
            map.TryAdd(row.VariantId, row.PromotionalPrice);
        }
        return map;
    }

    private async Task<decimal> CalculateCartSubtotalAsync(long cartId, CancellationToken ct)
    {
        var items = await LoadCartItemsWithDetailsAsync(cartId, ct);
        if (items.Count == 0) return 0m;
        var promoMap = await GetActivePromoPricesAsync(items.Select(i => i.VariantId).Distinct().ToList(), ct);
        return items.Sum(ci => ResolvePrice(ci.Variant, promoMap).CurrentPrice * ci.Quantity);
    }

    private async Task<Dictionary<long, (long? ParentId, bool IsVisible)>> LoadCategoryVisibilityMapAsync(CancellationToken ct) =>
        await _db.Categories
            .AsNoTracking()
            .ToDictionaryAsync(c => c.CategoryId, c => (c.ParentId, c.IsVisible), ct);

    private static bool IsCategoryTreeVisible(long categoryId, Dictionary<long, (long? ParentId, bool IsVisible)> map)
    {
        var currentId = (long?)categoryId;
        var guard = 0;
        while (currentId.HasValue && guard++ < 20)
        {
            if (!map.TryGetValue(currentId.Value, out var node)) return true;
            if (!node.IsVisible) return false;
            currentId = node.ParentId;
        }
        return true;
    }

    private static bool IsVariantEffectivelyVisible(
        ProductVariantEntity variant, Dictionary<long, (long? ParentId, bool IsVisible)> categoryMap) =>
        variant.IsActive
        && string.Equals(variant.Product.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase)
        && IsCategoryTreeVisible(variant.Product.CategoryId, categoryMap);

    private static void ValidateVariantActiveForAdd(
        ProductVariantEntity variant, Dictionary<long, (long? ParentId, bool IsVisible)> categoryMap)
    {
        if (!variant.IsActive)
        {
            throw AppException.BadRequest("Biến thể sản phẩm này hiện đã ngừng kinh doanh hoặc tạm khóa.", "INVALID_REQUEST");
        }
        if (!string.Equals(variant.Product.Status, "ACTIVE", StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.BadRequest("Sản phẩm hiện đã ngừng kinh doanh hoặc tạm ngừng phân phối.", "PRODUCT_INACTIVE");
        }
        if (!IsCategoryTreeVisible(variant.Product.CategoryId, categoryMap))
        {
            throw AppException.BadRequest("Sản phẩm thuộc danh mục hiện đang tạm ẩn hoặc ngừng phân phối.", "PRODUCT_INACTIVE");
        }
    }

    private static (decimal ListPrice, decimal CurrentPrice, bool IsFlashSale) ResolvePrice(
        ProductVariantEntity variant, Dictionary<long, decimal> promoMap)
    {
        var basePrice = variant.SalePrice > 0 ? variant.SalePrice : variant.ListPrice;
        if (promoMap.TryGetValue(variant.VariantId, out var promoPrice) && promoPrice > 0)
        {
            return (basePrice, promoPrice, true);
        }
        return (basePrice, basePrice, false);
    }
}
