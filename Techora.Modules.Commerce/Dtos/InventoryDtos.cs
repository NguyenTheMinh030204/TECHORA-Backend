using System.ComponentModel.DataAnnotations;
using Techora.Shared.Contracts;

namespace Techora.Modules.Commerce.Dtos;

public sealed record InventoryAdjustmentRequest(
    long? VariantId,
    string? Sku,
    [Required(ErrorMessage = "Số lượng kiểm kê thực tế không được để trống")]
    [Range(0, int.MaxValue, ErrorMessage = "Số lượng kiểm kê thực tế không được nhỏ hơn 0")]
    int? ActualCount,
    [Required(ErrorMessage = "Lý do điều chỉnh không được để trống")]
    string? Reason);

public sealed record InventorySummaryResponseDto(
    int TotalOnHand,
    int TotalReserved,
    int TotalAvailable,
    int LowStockCount);

public sealed record InventoryItemResponseDto(
    long InventoryId,
    long VariantId,
    long ProductId,
    string ProductName,
    string Sku,
    string? Color,
    int? RomGb,
    int OnHandQty,
    int ReservedQty,
    int AvailableQty,
    int MinThreshold,
    string Status,
    string UpdatedAt);

public sealed class AdminInventoryListResponseDto : PageResponse<InventoryItemResponseDto>
{
    public InventorySummaryResponseDto Summary { get; init; } = new(0, 0, 0, 0);
}

public sealed record InventoryTransactionItemResponseDto(
    long TxnId,
    string? Sku,
    string? ProductName,
    string FormCode,
    string TxnType,
    int QuantityChange,
    int QtyBefore,
    int QtyAfter,
    long? OrderId,
    string? Reason,
    string PerformedBy,
    string PerformedAt);

public sealed record AdminInventoryDetailResponseDto(
    long? InventoryId,
    long VariantId,
    long ProductId,
    string ProductName,
    string Sku,
    string? Color,
    int? RamGb,
    int? RomGb,
    string ConnectionType,
    decimal ListPrice,
    int OnHandQty,
    int ReservedQty,
    int AvailableQty,
    int MinThreshold,
    string Status,
    List<InventoryTransactionItemResponseDto> RecentTransactions,
    string UpdatedAt);

public sealed record InventoryAdjustmentResponseDto(
    long AdjustmentId,
    string FormCode,
    long VariantId,
    string Sku,
    string? ProductName,
    int QtyBefore,
    int QtyActual,
    int QuantityChange,
    int ReservedQty,
    int AvailableQty,
    string? Reason,
    string PerformedBy,
    string PerformedAt);

public sealed record LowStockItemResponseDto(
    long VariantId,
    long ProductId,
    string ProductName,
    string Sku,
    string? Color,
    int OnHandQty,
    int ReservedQty,
    int AvailableQty,
    int MinThreshold,
    int Deficit,
    string Status,
    int RecommendImportQty);

public sealed record StockOrderItem(long VariantId, int Quantity);

public sealed record ExportedStockItemDto(string Sku, int Quantity, int RemainingOnHand);
