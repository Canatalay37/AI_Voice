using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class OptionGroup : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid ProductId { get; set; }
    public string Name { get; set; } = "";
    public bool IsRequired { get; set; }
    public int MinSelect { get; set; }
    public int MaxSelect { get; set; } = 1;
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public List<Option> Options { get; set; } = [];
}
