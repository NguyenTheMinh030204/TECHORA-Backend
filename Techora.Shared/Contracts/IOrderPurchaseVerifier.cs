namespace Techora.Shared.Contracts;

public interface IOrderPurchaseVerifier
{
    Task<bool> VerifyDeliveredPurchaseAsync(
        long userId, long orderItemId, long productId, CancellationToken ct = default);
}
