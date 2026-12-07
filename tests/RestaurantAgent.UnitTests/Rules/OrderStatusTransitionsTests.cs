using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Domain.Rules;

namespace RestaurantAgent.UnitTests.Rules;

public class OrderStatusTransitionsTests
{
    [Theory]
    [InlineData(OrderType.Delivery, OrderStatus.Pending, OrderStatus.Preparing, true)]
    [InlineData(OrderType.Delivery, OrderStatus.Ready, OrderStatus.Confirmed, false)]
    [InlineData(OrderType.Pickup, OrderStatus.Ready, OrderStatus.OutForDelivery, false)]
    [InlineData(OrderType.Pickup, OrderStatus.Ready, OrderStatus.Completed, true)]
    [InlineData(OrderType.Delivery, OrderStatus.Preparing, OrderStatus.Cancelled, true)]
    [InlineData(OrderType.Delivery, OrderStatus.Completed, OrderStatus.Cancelled, false)]
    [InlineData(OrderType.Delivery, OrderStatus.Cancelled, OrderStatus.Pending, false)]
    [InlineData(OrderType.Delivery, OrderStatus.Pending, OrderStatus.Pending, false)]
    [InlineData(OrderType.Delivery, OrderStatus.Ready, OrderStatus.OutForDelivery, true)]
    [InlineData(OrderType.Delivery, OrderStatus.OutForDelivery, OrderStatus.Completed, true)]
    public void Transitions(OrderType type, OrderStatus from, OrderStatus to, bool expected) =>
        Assert.Equal(expected, OrderStatusTransitions.CanTransition(type, from, to));
}
