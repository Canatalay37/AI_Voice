using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using CartEntity = RestaurantAgent.Domain.Entities.Cart;

namespace RestaurantAgent.Application.Cart;

/// <summary>Prices a cart from the current menu. Prices are never stored in the cart.</summary>
public static class CartPricer
{
    /// <param name="products">Every product referenced by the cart, with OptionGroups.Options loaded.</param>
    public static CartSummary Price(CartEntity cart, IReadOnlyDictionary<Guid, Product> products, Tenant tenant)
    {
        var lines = cart.Items.OrderBy(i => i.Position).Select(item => PriceLine(item, products)).ToList();
        var subtotal = lines.Sum(l => l.LineTotal);
        var deliveryFee = cart.OrderType == OrderType.Delivery ? tenant.DeliveryFee : 0m;

        return new CartSummary(
            cart.Version, lines, subtotal, deliveryFee, subtotal + deliveryFee,
            cart.OrderType, cart.CustomerName, cart.CustomerPhone, cart.DeliveryAddress, cart.CustomerNote,
            MissingDetails(cart));
    }

    private static CartLine PriceLine(CartItem item, IReadOnlyDictionary<Guid, Product> products)
    {
        if (!products.TryGetValue(item.ProductId, out var product))
            throw new InvalidOperationException($"Product {item.ProductId} was not loaded for pricing.");

        var optionsById = product.OptionGroups
            .SelectMany(g => g.Options.Select(o => (Group: g, Option: o)))
            .ToDictionary(x => x.Option.Id);

        var available = product.IsActive && product.IsAvailable;
        var options = new List<(CartLineOption Line, int GroupSort, int OptionSort)>();
        foreach (var selected in item.Options)
        {
            if (!optionsById.TryGetValue(selected.OptionId, out var x))
            {
                available = false; // option no longer belongs to this product
                continue;
            }
            available &= x.Group.IsActive && x.Option.IsActive && x.Option.IsAvailable;
            options.Add((new CartLineOption(x.Option.Id, x.Group.Name, x.Option.Name, x.Option.PriceDelta), x.Group.SortOrder, x.Option.SortOrder));
        }

        var orderedOptions = options.OrderBy(o => o.GroupSort).ThenBy(o => o.OptionSort).Select(o => o.Line).ToList();
        var unitPrice = product.BasePrice + orderedOptions.Sum(o => o.PriceDelta);
        return new CartLine(item.Id, product.Id, product.Name, orderedOptions, unitPrice, item.Quantity,
            unitPrice * item.Quantity, item.Note, available);
    }

    private static List<string> MissingDetails(CartEntity cart)
    {
        var missing = new List<string>();
        if (cart.OrderType is null) missing.Add("orderType");
        if (string.IsNullOrWhiteSpace(cart.CustomerName)) missing.Add("customerName");
        if (string.IsNullOrWhiteSpace(cart.CustomerPhone)) missing.Add("customerPhone");
        if (cart.OrderType == OrderType.Delivery && string.IsNullOrWhiteSpace(cart.DeliveryAddress)) missing.Add("deliveryAddress");
        return missing;
    }
}
