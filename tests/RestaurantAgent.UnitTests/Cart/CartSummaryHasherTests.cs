using RestaurantAgent.Application.Cart;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.UnitTests.Cart;

public class CartSummaryHasherTests
{
    private readonly TestMenu _m = new();
    private readonly RestaurantAgent.Domain.Entities.Cart _cart;

    public CartSummaryHasherTests()
    {
        _cart = TestMenu.NewCart(OrderType.Delivery);
        TestMenu.AddLine(_cart, _m.Karisik, 1, _m.Buyuk);
    }

    private CartSummary Summary() => CartPricer.Price(_cart, _m.Products, _m.Napoli);

    [Fact]
    public void Same_summary_same_hash_different_version_same_hash()
    {
        var s = Summary();
        var h = CartSummaryHasher.Compute(s);
        Assert.Matches("^[0-9a-f]{64}$", h);
        Assert.Equal(h, CartSummaryHasher.Compute(Summary()));
        Assert.Equal(h, CartSummaryHasher.Compute(s with { Version = s.Version + 5, MissingDetails = ["x"] }));
    }

    [Fact]
    public void Price_change_changes_hash()
    {
        var before = CartSummaryHasher.Compute(Summary());
        _m.Karisik.BasePrice = 280;
        Assert.NotEqual(before, CartSummaryHasher.Compute(Summary()));
    }

    [Fact]
    public void Delivery_fee_change_changes_hash()
    {
        var before = CartSummaryHasher.Compute(Summary());
        _m.Napoli.DeliveryFee = 35;
        Assert.NotEqual(before, CartSummaryHasher.Compute(Summary()));
    }
}
