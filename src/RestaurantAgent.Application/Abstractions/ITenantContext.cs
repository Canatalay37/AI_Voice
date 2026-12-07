namespace RestaurantAgent.Application.Abstractions;

public interface ITenantContext
{
    Guid? TenantId { get; }
    void Set(Guid tenantId);
    /// <exception cref="InvalidOperationException">When no tenant has been set.</exception>
    Guid RequireTenantId();
}
