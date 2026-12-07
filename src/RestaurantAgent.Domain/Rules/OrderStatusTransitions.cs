using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Domain.Rules;

public static class OrderStatusTransitions
{
    /// <summary>
    /// Status only moves forward (steps may be skipped). OutForDelivery is delivery-only.
    /// Cancelled is reachable from any non-final status. Completed and Cancelled are final.
    /// </summary>
    public static bool CanTransition(OrderType type, OrderStatus from, OrderStatus to)
    {
        if (from is OrderStatus.Completed or OrderStatus.Cancelled) return false;
        if (to == OrderStatus.Cancelled) return true;
        if (to == OrderStatus.OutForDelivery && type != OrderType.Delivery) return false;
        return to > from;
    }
}
