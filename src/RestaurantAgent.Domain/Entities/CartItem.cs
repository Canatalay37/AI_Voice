using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class CartItem : Entity
{
    public Guid CartId { get; set; }
    public Guid ProductId { get; set; }
    public int Quantity { get; set; }
    public string? Note { get; set; }
    /// <summary>Insertion order within the cart (lines are listed in this order).</summary>
    public int Position { get; set; }
    public List<CartItemOption> Options { get; set; } = [];
}
