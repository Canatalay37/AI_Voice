using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class CartItemOption : Entity
{
    public Guid CartItemId { get; set; }
    public Guid OptionId { get; set; }
}
