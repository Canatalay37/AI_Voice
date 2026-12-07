namespace RestaurantAgent.Application.Abstractions;

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}
