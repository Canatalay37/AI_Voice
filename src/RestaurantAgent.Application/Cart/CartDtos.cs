using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Cart;

public record CartLineOption(Guid OptionId, string GroupName, string Name, decimal PriceDelta);

public record CartLine(
    Guid CartItemId, Guid ProductId, string ProductName, IReadOnlyList<CartLineOption> Options,
    decimal UnitPrice, int Quantity, decimal LineTotal, string? Note, bool Available);

public record CartSummary(
    int Version, IReadOnlyList<CartLine> Lines, decimal Subtotal, decimal DeliveryFee, decimal Total,
    OrderType? OrderType, string? CustomerName, string? CustomerPhone, string? DeliveryAddress, string? Note,
    IReadOnlyList<string> MissingDetails);
