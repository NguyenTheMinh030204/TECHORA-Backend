using System.ComponentModel.DataAnnotations;

namespace Techora.Modules.Commerce.Dtos;

public sealed record PromotionVariantItemRequest(
    [Required(ErrorMessage = "Mã biến thể (variantId) không được để trống")]
    long? VariantId,
    [Required(ErrorMessage = "Giá khuyến mãi (promoPrice) không được để trống")]
    [Range(typeof(decimal), "0.01", "999999999999", ErrorMessage = "Giá khuyến mãi phải lớn hơn 0")]
    decimal? PromoPrice);

public sealed record CreatePromotionRequest(
    [Required(ErrorMessage = "Tên chiến dịch khuyến mãi không được để trống")]
    string? Name,
    string? Description,
    [Required(ErrorMessage = "Thời gian bắt đầu (startAt) không được để trống")]
    string? StartAt,
    [Required(ErrorMessage = "Thời gian kết thúc (endAt) không được để trống")]
    string? EndAt,
    string? Status,
    [Required(ErrorMessage = "Danh sách biến thể áp dụng không được để trống")]
    [MinLength(1, ErrorMessage = "Danh sách biến thể áp dụng không được để trống")]
    List<PromotionVariantItemRequest>? Variants);

public sealed record UpdatePromotionStatusRequest(
    [Required(ErrorMessage = "Trạng thái (status) không được để trống")]
    string? Status,
    string? Reason = null);

public sealed record ActivePromotionVariantResponseDto(
    long PromoVariantId,
    long VariantId,
    long ProductId,
    string ProductName,
    string Sku,
    string? Color,
    int? RomGb,
    decimal ListPrice,
    decimal PromoPrice,
    int DiscountPercent,
    int AvailableQty);

public sealed record ActivePromotionResponseDto(
    long PromotionId,
    string Name,
    string? Description,
    string? StartAt,
    string? EndAt,
    string Status,
    List<ActivePromotionVariantResponseDto> Variants);

public sealed record AdminPromotionItemResponseDto(
    long PromotionId,
    string Name,
    string? Description,
    string? StartAt,
    string? EndAt,
    string Status,
    int AppliedVariantsCount,
    string CreatedBy,
    string CreatedAt,
    List<ActivePromotionVariantResponseDto> Variants);

public sealed record CreatePromotionResponseDto(
    long PromotionId,
    string Name,
    int AppliedVariantsCount,
    string Status,
    string? StartAt,
    string? EndAt,
    string CreatedAt);

public sealed record UpdatePromotionStatusResponseDto(
    long PromotionId,
    string Status,
    string UpdatedAt);

public sealed record ApplyVoucherRequest(
    [Required(ErrorMessage = "Mã giảm giá (code) không được để trống")]
    string? Code,
    [Required(ErrorMessage = "Tổng tiền đơn hàng (subtotal) không được để trống")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "Tổng tiền đơn hàng không được nhỏ hơn 0")]
    decimal? Subtotal);

public sealed record ApplyVoucherResponseDto(
    long VoucherId,
    string Code,
    string DiscountType,
    decimal DiscountValue,
    decimal DiscountAmount,
    decimal OriginalSubtotal,
    decimal FinalSubtotal);

public sealed record ValidVoucherResponseDto(
    long VoucherId,
    string Code,
    string VoucherName,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscount,
    decimal? MinOrderValue,
    int? UsageLimit,
    int UsedCount,
    int? RemainingCount,
    string? StartAt,
    string? ExpiredAt);

public sealed record CreateVoucherRequest(
    [Required(ErrorMessage = "Mã voucher không được để trống")]
    [StringLength(15, ErrorMessage = "Mã voucher không được vượt quá 15 ký tự")]
    string? Code,
    [StringLength(255, ErrorMessage = "Tên voucher không được vượt quá 255 ký tự")]
    string? VoucherName,
    [Required(ErrorMessage = "Loại giảm giá (discountType) không được để trống (FIXED hoặc PERCENT)")]
    string? DiscountType,
    [Required(ErrorMessage = "Mức giảm (discountValue) không được để trống")]
    [Range(typeof(decimal), "0", "999999999999", ErrorMessage = "Mức giảm không được nhỏ hơn 0")]
    decimal? DiscountValue,
    decimal? MaxDiscount,
    decimal? MinOrderValue,
    [Required(ErrorMessage = "Hạn mức sử dụng (usageLimit) không được để trống")]
    [Range(1, int.MaxValue, ErrorMessage = "Hạn mức sử dụng phải lớn hơn 0")]
    int? UsageLimit,
    [Required(ErrorMessage = "Thời gian bắt đầu (startAt) không được để trống")]
    string? StartAt,
    [Required(ErrorMessage = "Thời gian hết hạn (expiredAt) không được để trống")]
    string? ExpiredAt,
    bool? IsActive = true);

public sealed record AdminVoucherItemResponseDto(
    long VoucherId,
    string Code,
    string VoucherName,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscount,
    decimal? MinOrderValue,
    int? UsageLimit,
    int UsedCount,
    string? StartAt,
    string? ExpiredAt,
    bool IsActive);

public sealed record CreateVoucherResponseDto(
    long VoucherId,
    string Code,
    string VoucherName,
    string DiscountType,
    decimal DiscountValue,
    decimal? MaxDiscount,
    decimal? MinOrderValue,
    int? UsageLimit,
    string? StartAt,
    string? ExpiredAt,
    bool IsActive,
    string CreatedAt);

public sealed record ToggleVoucherResponseDto(
    long VoucherId,
    string Code,
    bool IsActive,
    string UpdatedAt);
