using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.IntegrationTests;

public sealed class FakeClock : IClock
{
    /// <summary>Default: Monday 2026-12-07 13:00 Istanbul — both seeded restaurants are open.</summary>
    public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.Parse("2026-12-07T10:00:00Z");
}
