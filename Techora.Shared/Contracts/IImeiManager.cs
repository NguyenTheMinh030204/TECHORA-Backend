namespace Techora.Shared.Contracts;

public sealed record OrderImeiAssignment(
    long OrderItemId,
    long VariantId,
    int Quantity,
    IReadOnlyList<string>? ImeiCodes);

public interface IImeiManager
{
    /// <summary>Đăng ký danh sách IMEI (hoặc tự sinh chuẩn Luhn) cho biến thể khi tạo mới hoặc nhập kho.</summary>
    Task<List<string>> RegisterVariantImeisAsync(
        long variantId,
        int quantity,
        IReadOnlyList<string>? imeiCodes,
        bool autoGenerate,
        long? operatorUserId,
        string? note,
        CancellationToken ct = default,
        int? warrantyMonths = null);

    /// <summary>Gán và xuất kho IMEI thật cho các dòng đơn hàng có bật TrackImei.</summary>
    Task AssignImeisForOrderAsync(
        long orderId,
        IReadOnlyList<OrderImeiAssignment> items,
        long operatorUserId,
        CancellationToken ct = default);

    /// <summary>Kích hoạt hạn bảo hành cho toàn bộ IMEI của đơn hàng khi giao thành công.</summary>
    Task ActivateWarrantyForOrderAsync(
        long orderId,
        DateTime deliveredAtUtc,
        CancellationToken ct = default);

    /// <summary>Xử lý IMEI khi duyệt đổi trả: nguyên vẹn thì nhập lại kho bán tiếp, lỗi thì đánh dấu DEFECTIVE.</summary>
    Task HandleReturnImeisAsync(
        long orderId,
        long variantId,
        int quantity,
        bool intact,
        long operatorUserId,
        string? note,
        CancellationToken ct = default);

    /// <summary>Lấy danh sách IMEI đã xuất theo từng OrderItemId của đơn hàng.</summary>
    Task<Dictionary<long, List<string>>> GetOrderItemImeisAsync(
        long orderId,
        CancellationToken ct = default);

    /// <summary>Lấy danh sách IMEI đã xuất theo từng OrderItemId cho nhiều đơn hàng.</summary>
    Task<Dictionary<long, List<string>>> GetOrderItemImeisByOrderIdsAsync(
        IReadOnlyList<long> orderIds,
        CancellationToken ct = default);

    /// <summary>Lấy danh sách IMEI đã xuất theo từng OrderId (batch cho bảng vận đơn).</summary>
    Task<Dictionary<long, List<string>>> GetOrderImeisBatchAsync(
        IReadOnlyList<long> orderIds,
        CancellationToken ct = default);

    /// <summary>Lấy danh sách IMEI IN_STOCK theo từng VariantId.</summary>
    Task<Dictionary<long, List<string>>> GetAvailableImeisByVariantsAsync(
        IReadOnlyList<long> variantIds,
        int limitPerVariant = 100,
        CancellationToken ct = default);

    /// <summary>Trả lại IMEI về IN_STOCK khi đơn hàng hoặc vận đơn bị hủy trước khi giao.</summary>
    Task ReleaseImeisForOrderAsync(
        long orderId,
        long? operatorUserId,
        string? note,
        CancellationToken ct = default);
}
