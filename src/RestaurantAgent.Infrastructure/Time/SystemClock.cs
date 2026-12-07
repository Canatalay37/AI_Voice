using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
