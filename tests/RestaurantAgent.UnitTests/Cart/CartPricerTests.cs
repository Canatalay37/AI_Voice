using RestaurantAgent.Application.Cart;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.UnitTests.Cart;

public class CartPricerTests
{
    private readonly TestMenu _m = new();

    [Fact]
    public void Unit_price_includes_option_deltas()
    {
        var cart = TestMenu.NewCart(OrderType.Pickup);
        TestMenu.AddLine(cart, _m.Karisik, 2, _m.Buyuk, _m.EkstraPeynir);
        var line = Assert.Single(CartPricer.Price(cart, _m.Products, _m.Napoli).Lines);
        Assert.Equal(365m, line.UnitPrice);
        Assert.Equal(730m, line.LineTotal);
        Assert.True(line.Available);
        Assert.Equal(["Boy", "Ekstralar"], line.Options.Select(o => o.GroupName));
    }

    [Fact]
    public void Delivery_adds_fee_pickup_does_not()
    {
        var cart = TestMenu.NewCart(OrderType.Delivery);
        TestMenu.AddLine(cart, _m.Karisik, 1, _m.Buyuk);
        var delivery = CartPricer.Price(cart, _m.Products, _m.Napoli);
        Assert.Equal(340m, delivery.Subtotal);
        Assert.Equal(30m, delivery.DeliveryFee);
        Assert.Equal(370m, delivery.Total);

        cart.OrderType = OrderType.Pickup;
        var pickup = CartPricer.Price(cart, _m.Products, _m.Napoli);
        Assert.Equal(0m, pickup.DeliveryFee);
        Assert.Equal(340m, pickup.Total);
    }

    [Fact]
    public void Missing_details_for_empty_delivery_cart() =>
        Assert.Equal(["customerName", "customerPhone", "deliveryAddress"],
            CartPricer.Price(TestMenu.NewCart(OrderType.Delivery), _m.Products, _m.Napoli).MissingDetails);

    [Fact]
    public void Missing_order_type_is_reported_and_no_address_needed() =>
        Assert.Equal(["orderType", "customerName", "customerPhone"],
            CartPricer.Price(TestMenu.NewCart(), _m.Products, _m.Napoli).MissingDetails);

    [Fact]
    public void Unavailable_product_line_is_flagged()
    {
        var cart = TestMenu.NewCart(OrderType.Pickup);
        TestMenu.AddLine(cart, _m.Sufle, 1);
        var summary = CartPricer.Price(cart, _m.Products, _m.Napoli);
        var line = Assert.Single(summary.Lines);
        Assert.False(line.Available);
        Assert.Equal(110m, summary.Subtotal);
    }

    [Fact]
    public void Unavailable_option_flags_line()
    {
        var cart = TestMenu.NewCart(OrderType.Pickup);
        TestMenu.AddLine(cart, _m.Karisik, 1, _m.Buyuk, _m.Mantar);
        _m.Mantar.IsAvailable = false;
        Assert.False(Assert.Single(CartPricer.Price(cart, _m.Products, _m.Napoli).Lines).Available);
    }

    [Fact]
    public void Lines_follow_insertion_order()
    {
        var cart = TestMenu.NewCart(OrderType.Pickup);
        TestMenu.AddLine(cart, _m.Sufle, 1);
        TestMenu.AddLine(cart, _m.Karisik, 1, _m.Kucuk);
        cart.Items.Reverse();
        Assert.Equal(["Sufle", "Karışık"], CartPricer.Price(cart, _m.Products, _m.Napoli).Lines.Select(l => l.ProductName));
    }
}
