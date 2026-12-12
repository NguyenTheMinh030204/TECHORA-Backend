using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Techora.Shared.Contracts;

namespace Techora.Modules.Commerce.Dtos;

public sealed record CartItemAddRequest(
    [Required(ErrorMessage = "Mã biến thể (variantId) không được để trống")]
    long? VariantId,
    int? Quantity = 1);

public sealed record CartItemUpdateRequest(
    [Required(ErrorMessage = "Số lượng (quantity) không được để trống")]
    int? Quantity);

public sealed class CartSyncRequest
{
    public List<CartItemAddRequest>? GuestItems { get; set; }

    // Giữ tương thích với client cũ còn gửi "items" thay vì "guestItems".
    [JsonPropertyName("items")]
    public List<CartItemAddRequest>? Items { get; set; }

    public List<CartItemAddRequest> ResolveItems() => GuestItems ?? Items ?? [];
}

public sealed record CartItemResponseDto(
    long CartItemId,
    long? VariantId,
    long? ProductId,
    string ProductName,
    string Sku,
    string Color,
    int? RamGb,
    int? RomGb,
    string? ImageUrl,
    decimal ListPrice,
    decimal CurrentPrice,
    bool IsFlashSale,
    int Quantity,
    decimal LineTotal,
    int AvailableStock,
    bool InStock,
    bool IsAvailable,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    string? UnavailableReason,
    DateTime AddedAt);

public sealed record CartResponseDto(
    long? CartId,
    long UserId,
    List<CartItemResponseDto> Items,
    int TotalQuantity,
    decimal Subtotal,
    DateTime? UpdatedAt);

public sealed record CartItemAddResponseDto(
    long CartItemId,
    long VariantId,
    int Quantity,
    int TotalCartItems);

public sealed record CartItemUpdateResponseDto(
    long CartItemId,
    long VariantId,
    int Quantity,
    decimal LineTotal,
    decimal NewSubtotal);

public sealed record CartItemDeleteResponseDto(
    long DeletedItemId,
    int RemainingItems,
    decimal NewSubtotal);

public sealed record CartSkippedItemDto(
    long VariantId,
    int? RequestedQuantity,
    string Reason);

public sealed record CartSyncResponseDto(
    long CartId,
    int TotalItems,
    int SyncedCount,
    decimal Subtotal,
    List<CartSkippedItemDto> SkippedItems);

public sealed record WishlistToggleRequest(
    [Required(ErrorMessage = "Mã sản phẩm (productId) không được để trống")]
    long? ProductId);

public sealed record WishlistToggleResponseDto(
    long ProductId,
    bool IsFavorite,
    string Message);

public sealed record WishlistProductResponseDto(
    long WishlistId,
    long ProductId,
    string ProductName,
    string? Slug,
    string? ThumbnailUrl,
    decimal? BasePrice,
    decimal? PriceFrom,
    string Status,
    List<string> Images,
    List<string> Specs,
    int VariantCount,
    DateTime AddedAt);

public sealed record WishlistListResponseDto(
    List<WishlistProductResponseDto> Items,
    long Total,
    PageResponse<WishlistProductResponseDto> PageInfo);
