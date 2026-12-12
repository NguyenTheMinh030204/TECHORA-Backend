using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace Techora.Modules.Catalog.Dtos;

// ============================================================================
// STORAGE DTOs (1-to-1 parity with Frontend storageService.ts)
// ============================================================================

public sealed record PresignedFileSpec(
    [Required] string FileName,
    [Required] string ContentType,
    long FileSize);

public sealed record CreatePresignedUrlsRequest(
    [Required] string StorageType,
    long? ProductId,
    long? BrandId,
    [Required, MinLength(1)] List<PresignedFileSpec> Files);

public sealed record StoragePresignedUploadItemDto(
    string UploadId,
    string UploadUrl,
    string Bucket,
    string ObjectKey,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    string ExpiresAt,
    long ExpiresAtEpochMs,
    int ExpiresInSeconds,
    Dictionary<string, string> RequiredHeaders);

public sealed record ConfirmUploadRequest(
    [Required] string UploadId,
    [Required] string ObjectKey,
    bool? IsPrimary,
    int? SortOrder);

public sealed record StorageFileResponseDto(
    string UploadId,
    string ImageUrl,
    string CanonicalUrl,
    string AccessUrl,
    string Bucket,
    string ObjectKey,
    string OriginalFileName,
    string ContentType,
    long FileSize,
    bool? IsPrimary,
    int? SortOrder,
    string Status);

// ============================================================================
// CATEGORY & BRAND DTOs
// ============================================================================

public sealed record CategoryItemDto(
    long CategoryId,
    long? ParentId,
    string? ParentName,
    string Name,
    string Slug,
    string Description,
    bool IsVisible,
    int ProductCount,
    JsonElement? VariantSchema,
    JsonElement? EffectiveVariantSchema,
    List<CategoryItemDto> Children,
    string CreatedAt,
    string UpdatedAt);

public sealed record CategoryPayloadRequest(
    long? ParentId,
    [Required, MaxLength(150)] string Name,
    string? Slug,
    string? Description,
    bool? IsVisible,
    JsonElement? VariantSchema);

public sealed record BrandItemDto(
    long BrandId,
    string Name,
    string Slug,
    string? LogoUrl,
    string Description,
    bool IsVisible,
    int TotalProducts,
    List<long> CategoryIds);

public sealed record BrandPayloadRequest(
    [Required, MaxLength(150)] string Name,
    string? Slug,
    string? LogoUrl,
    string? LogoUploadId,
    string? Description,
    bool? IsVisible,
    List<long>? CategoryIds);

// ============================================================================
// PRODUCT DTOs (Client & Admin)
// ============================================================================

public sealed record ProductImageDto(long ImageId, string ImageUrl, bool IsPrimary, int SortOrder, string? ObjectKey);
public sealed record ProductSpecItemDto(long SpecId, string SpecName, string Name, string SpecValue, string Value, int SortOrder);
public sealed record ProductSpecGroupDto(string GroupName, List<ProductSpecItemDto> Items);

public sealed record ProductVariantDto(
    long VariantId,
    string Sku,
    string VariantName,
    string? Color,
    int? RamGb,
    int? RomGb,
    string? ConnectionType,
    JsonElement? Attributes,
    decimal ListPrice,
    decimal SalePrice,
    decimal? CompareAtPrice,
    int AvailableQty,
    int OnHandQty,
    int ReservedQty,
    string? ImageUrl,
    bool IsActive,
    string Status);

public sealed record CategoryRefDto(long CategoryId, string Name, bool EffectiveVisible, long? ParentId, string? ParentName);
public sealed record BrandRefDto(long BrandId, string Name, string? LogoUrl);

public sealed record ProductDto(
    long ProductId,
    string Name,
    long BrandId,
    string BrandName,
    BrandRefDto Brand,
    long CategoryId,
    string CategoryName,
    CategoryRefDto Category,
    string? PrimaryImage,
    string? Thumbnail,
    List<ProductImageDto> Images,
    List<ProductSpecGroupDto> Specs,
    List<ProductVariantDto> Variants,
    List<string> AvailableColors,
    decimal MinPrice,
    decimal MaxPrice,
    decimal OriginalPrice,
    decimal SalePrice,
    double Rating,
    int ReviewCount,
    string? Description,
    string? WarrantyPolicy,
    string Status,
    bool IsAvailable,
    int SoldCount,
    string CreatedAt,
    string UpdatedAt);

public sealed record PaginationDto(int CurrentPage, int PageSize, long TotalItems, int TotalPages);
public sealed record ProductListResponseDto(List<ProductDto> Items, long Total, PaginationDto Pagination);

public sealed record CreateProductImageRequest(string ImageUrl, bool IsPrimary, int SortOrder, string? UploadId, string? ObjectKey);
public sealed record CreateProductSpecRequest(string GroupName, string SpecName, string SpecValue, int? SortOrder);

public sealed record CreateProductVariantRequest(
    [Required] string Sku,
    string? Color,
    int? RamGb,
    int? RomGb,
    string? ConnectionType,
    JsonElement? Attributes,
    decimal ListPrice,
    decimal? SalePrice,
    decimal? CompareAtPrice,
    int InitialOnHandQty = 0,
    int? MinThreshold = 5,
    string? ImageUrl = null);

public sealed record CreateAdminProductRequest(
    long CategoryId,
    long BrandId,
    [Required, MaxLength(255)] string Name,
    string? Description,
    string? WarrantyPolicy,
    string? Status,
    List<CreateProductImageRequest>? Images,
    List<CreateProductSpecRequest>? Specs,
    [Required, MinLength(1)] List<CreateProductVariantRequest> Variants);

public sealed record UpdateAdminProductRequest(
    string? Name,
    long? CategoryId,
    long? BrandId,
    string? Description,
    string? WarrantyPolicy,
    List<CreateProductSpecRequest>? Specs,
    List<CreateProductImageRequest>? Images);

public sealed record UpdateProductVariantRequest(
    string? Sku,
    string? Color,
    int? RamGb,
    int? RomGb,
    string? ConnectionType,
    JsonElement? Attributes,
    decimal? ListPrice,
    decimal? SalePrice,
    decimal? CompareAtPrice,
    string? ImageUrl,
    bool? IsActive);

public sealed record UpdateProductStatusRequest([Required] string Status);

// ============================================================================
// REVIEW DTOs
// ============================================================================

public sealed record ReviewItemDto(
    long ReviewId,
    long? OrderItemId,
    long ProductId,
    string ProductName,
    string CustomerName,
    string UserName,
    string CustomerPhone,
    int Rating,
    string Comment,
    string? Reply,
    string? StoreReply,
    string? RepliedAt,
    List<string> ImageUrls,
    List<string> Images,
    bool IsVerifiedPurchase,
    string Status,
    string CreatedAt,
    string UpdatedAt);

public sealed record ReviewPageInfoDto(int Page, int Size, int TotalPages, long TotalElements, bool HasNext);

public sealed record ProductReviewsResponseDto(
    List<ReviewItemDto> Items,
    int TotalReviews,
    double AverageRating,
    ReviewPageInfoDto PageInfo);

public sealed record AdminReviewsResponseDto(List<ReviewItemDto> Items, ReviewPageInfoDto PageInfo);

public sealed record CreateReviewRequest(
    long ProductId,
    long? OrderItemId,
    [Range(1, 5)] int Rating,
    [Required] string Comment,
    List<string>? UploadIds,
    List<string>? ImageUrls);

public sealed record ReplyReviewRequest([Required] string Reply);
public sealed record UpdateReviewVisibilityRequest([Required] string Status);
