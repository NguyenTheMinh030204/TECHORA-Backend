namespace Techora.Shared.Contracts;

public interface IOrderCodeLookup
{
    Task<Dictionary<long, string>> GetOrderCodesByIdsAsync(
        IReadOnlyList<long> orderIds,
        CancellationToken ct = default);
}
