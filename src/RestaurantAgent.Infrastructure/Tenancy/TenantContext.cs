using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.Infrastructure.Tenancy;

public sealed class TenantContext : ITenantContext
{
    public Guid? TenantId { get; private set; }

    public void Set(Guid tenantId) => TenantId = tenantId;

    public Guid RequireTenantId() =>
        TenantId ?? throw new InvalidOperationException("Tenant context is not set.");
}
