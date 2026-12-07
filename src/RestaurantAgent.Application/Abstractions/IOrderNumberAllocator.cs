namespace RestaurantAgent.Application.Abstractions;

public interface IOrderNumberAllocator
{
    /// <summary>
    /// Increments the tenant's order counter inside the current transaction and returns the new value.
    /// Holds a row lock on the tenant until the transaction ends, so confirmations per tenant are serialized.
    /// </summary>
    Task<int> NextAsync(Guid tenantId, CancellationToken ct);
}
