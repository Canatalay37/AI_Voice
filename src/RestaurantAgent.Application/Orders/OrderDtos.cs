using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Orders;

public record ConfirmOrderResult(Guid OrderId, int OrderNumber, decimal Total, bool AlreadyExisted);

public record OrderItemOptionDto(Guid OptionId, string OptionGroupName, string OptionName, decimal PriceDelta);

public record OrderItemDto(
    Guid Id, Guid ProductId, string ProductName, decimal UnitPrice, int Quantity, decimal LineTotal, string? Note,
    IReadOnlyList<OrderItemOptionDto> Options);

public record OrderDto(
    Guid Id, int OrderNumber, Guid ConversationId, Guid CustomerId, OrderType OrderType, OrderStatus Status,
    decimal Subtotal, decimal DeliveryFee, decimal Total, string CustomerName, string CustomerPhone,
    string? DeliveryAddress, string? CustomerNote, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt,
    IReadOnlyList<OrderItemDto> Items);

public record ChangeOrderStatusRequest(OrderStatus Status);
