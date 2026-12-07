using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class OrderItemOption : Entity
{
    public Guid OrderItemId { get; set; }
    public Guid OptionId { get; set; }
    public string OptionGroupName { get; set; } = "";
    public string OptionName { get; set; } = "";
    public decimal PriceDelta { get; set; }
}
