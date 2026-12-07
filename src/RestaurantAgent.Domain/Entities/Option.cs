using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class Option : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid OptionGroupId { get; set; }
    public OptionGroup? OptionGroup { get; set; }
    public string Name { get; set; } = "";
    public decimal PriceDelta { get; set; }
    public bool IsAvailable { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
