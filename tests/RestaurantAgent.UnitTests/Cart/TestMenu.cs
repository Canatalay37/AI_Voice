using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.UnitTests.Cart;

/// <summary>In-memory slice of the seed menu for pure tests.</summary>
public sealed class TestMenu
{
    public Tenant Napoli { get; } = new() { Name = "Napoli Pizza", AcceptsDelivery = true, AcceptsPickup = true, DeliveryFee = 30, MinOrderAmount = 200 };
    public Product Karisik { get; }
    public Product Sufle { get; }
    public Product Burger { get; }
    public Option Kucuk => Opt(Karisik, "Küçük");
    public Option Buyuk => Opt(Karisik, "Büyük");
    public Option EkstraPeynir => Opt(Karisik, "Ekstra Peynir");
    public Option Mantar => Opt(Karisik, "Mantar");
    public Option Bacon => Opt(Burger, "Bacon");

    public TestMenu()
    {
        Karisik = new Product { TenantId = Napoli.Id, Name = "Karışık", BasePrice = 260 };
        AddGroup(Karisik, "Boy", true, 1, 1, ("Küçük", 0), ("Orta", 40), ("Büyük", 80));
        AddGroup(Karisik, "Ekstralar", false, 0, 3, ("Ekstra Peynir", 25), ("Mantar", 15), ("Zeytin", 10));
        Sufle = new Product { TenantId = Napoli.Id, Name = "Sufle", BasePrice = 110, IsAvailable = false };
        Burger = new Product { Name = "Klasik", BasePrice = 210 };
        AddGroup(Burger, "Ekstralar", false, 0, 2, ("Ekstra Peynir", 30), ("Bacon", 45));
    }

    public IReadOnlyDictionary<Guid, Product> Products => new[] { Karisik, Sufle, Burger }.ToDictionary(p => p.Id);

    public static Option Opt(Product p, string name) => p.OptionGroups.SelectMany(g => g.Options).Single(o => o.Name == name);

    public static RestaurantAgent.Domain.Entities.Cart NewCart(OrderType? type = null) => new() { OrderType = type };

    public static CartItem AddLine(RestaurantAgent.Domain.Entities.Cart cart, Product p, int qty, params Option[] options)
    {
        var item = new CartItem { CartId = cart.Id, ProductId = p.Id, Quantity = qty, Position = cart.Items.Count + 1 };
        item.Options.AddRange(options.Select(o => new CartItemOption { CartItemId = item.Id, OptionId = o.Id }));
        cart.Items.Add(item);
        return item;
    }

    private static void AddGroup(Product p, string name, bool required, int min, int max, params (string Name, decimal Delta)[] options)
    {
        var g = new OptionGroup { ProductId = p.Id, Name = name, IsRequired = required, MinSelect = min, MaxSelect = max, SortOrder = p.OptionGroups.Count + 1 };
        foreach (var (n, d) in options)
            g.Options.Add(new Option { OptionGroupId = g.Id, OptionGroup = g, Name = n, PriceDelta = d, SortOrder = g.Options.Count + 1 });
        p.OptionGroups.Add(g);
    }
}
