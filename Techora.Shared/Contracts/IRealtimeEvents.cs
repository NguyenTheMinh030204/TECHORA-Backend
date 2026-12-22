namespace Techora.Shared.Contracts;

public interface IStorefrontRealtimeNotifier
{
    Task NotifyCatalogUpdatedAsync(
        string domain, string action, long? entityId = null, CancellationToken ct = default);

    Task NotifyUserOrderUpdatedAsync(
        long userId, long orderId, string orderCode, string status, string paymentStatus, CancellationToken ct = default);
}

public interface IAdminRealtimeNotifier
{
    void Publish(string domain, string action, string? referenceCode = null, string? message = null);
}
