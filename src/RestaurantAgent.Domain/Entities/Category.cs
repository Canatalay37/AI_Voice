using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class Category : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Product> Products { get; set; } = [];
}
