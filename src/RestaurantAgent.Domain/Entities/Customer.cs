using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class Customer : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public string Phone { get; set; } = "";
    public string? Name { get; set; }
    public string? LastAddress { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}
