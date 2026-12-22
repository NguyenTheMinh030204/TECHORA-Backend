using System.ComponentModel.DataAnnotations;

namespace Techora.Commerce.DTOs;

public sealed record AdminImeiItemDto(
    long ImeiId,
    string ImeiCode,
    long VariantId,
    string Sku,
    long ProductId,
    string ProductName,
    string? VariantName,
    string Status,
    long? OrderId,
    long? OrderItemId,
    int WarrantyMonths,
    string? SoldAt,
    string? WarrantyExpiresAt,
    string? Notes,
    string CreatedAt,
    string UpdatedAt,
    string? OrderCode = null);

public sealed record AdminImeiSummaryDto(
    long Total,
    long InStock,
    long Sold,
    long Defective);

public sealed record AdminImeiListResponseDto(
    List<AdminImeiItemDto> Items,
    int Page,
    int Size,
    long TotalElements,
    int TotalPages,
    bool HasNext,
    AdminImeiSummaryDto Summary);

public sealed record ImportImeisRequest(
    [Required] long VariantId,
    [Range(1, 500)] int Quantity,
    List<string>? ImeiCodes = null,
    bool AutoGenerate = false,
    [Range(1, 60)] int WarrantyMonths = 12,
    string? Reason = null);

public sealed record ImportImeisResponseDto(
    long TxnId,
    string FormCode,
    long VariantId,
    string Sku,
    int ImportedQty,
    int QtyBefore,
    int QtyAfter,
    List<string> ImeiCodes,
    string CreatedAt);

public sealed record GenerateImeiPreviewRequest(
    [Required] long VariantId,
    [Range(1, 500)] int Count);

public sealed record UpdateImeiStatusRequest(
    [Required] string Status,
    string? Note = null);

public sealed record ImeiHistoryItemDto(
    long HistoryId,
    string Action,
    long? OrderId,
    string? PerformedByName,
    string? Note,
    string CreatedAt);

public sealed record PublicWarrantyLookupDto(
    string ImeiCode,
    string ProductName,
    string? VariantName,
    string Sku,
    string Status,
    int WarrantyMonths,
    string? SoldAt,
    string? WarrantyExpiresAt,
    bool IsWarrantyActive,
    int? RemainingDays);
