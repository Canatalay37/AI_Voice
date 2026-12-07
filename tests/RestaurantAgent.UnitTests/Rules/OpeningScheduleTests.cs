using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Rules;

namespace RestaurantAgent.UnitTests.Rules;

public class OpeningScheduleTests
{
    private const string Tz = "Europe/Istanbul";

    private static OpeningHour H(DayOfWeek d, int oh, int om, int ch, int cm) =>
        new() { DayOfWeek = d, OpensAt = new TimeOnly(oh, om), ClosesAt = new TimeOnly(ch, cm) };

    // Monday 11:00–15:00 and 18:00–23:00 (2026-12-07 is a Monday)
    private static readonly OpeningHour[] Monday =
    [
        H(DayOfWeek.Monday, 18, 0, 23, 0),
        H(DayOfWeek.Monday, 11, 0, 15, 0),
    ];

    // Friday 18:00–02:00 (2026-12-11 is a Friday)
    private static readonly OpeningHour[] FridayOvernight = [H(DayOfWeek.Friday, 18, 0, 2, 0)];

    [Theory]
    [InlineData("2026-12-07T09:00:00Z", true)]   // 12:00 local
    [InlineData("2026-12-07T13:00:00Z", false)]  // 16:00 local, between ranges
    [InlineData("2026-12-07T19:30:00Z", true)]   // 22:30 local
    [InlineData("2026-12-07T20:00:00Z", false)]  // 23:00 local, close is exclusive
    public void Two_ranges_same_day(string utc, bool expected) =>
        Assert.Equal(expected, OpeningSchedule.IsOpen(Monday, DateTimeOffset.Parse(utc), Tz));

    [Fact]
    public void Overnight_range_open_after_midnight_next_day() =>
        Assert.True(OpeningSchedule.IsOpen(FridayOvernight, DateTimeOffset.Parse("2026-12-11T22:30:00Z"), Tz)); // Sat 01:30 local

    [Fact]
    public void Overnight_range_open_before_midnight() =>
        Assert.True(OpeningSchedule.IsOpen(FridayOvernight, DateTimeOffset.Parse("2026-12-11T17:00:00Z"), Tz)); // Fri 20:00 local

    [Fact]
    public void Overnight_range_closed_at_close_time() =>
        Assert.False(OpeningSchedule.IsOpen(FridayOvernight, DateTimeOffset.Parse("2026-12-11T23:00:00Z"), Tz)); // Sat 02:00 local

    [Fact]
    public void Day_without_rows_is_closed() =>
        Assert.False(OpeningSchedule.IsOpen(Monday, DateTimeOffset.Parse("2026-12-08T09:00:00Z"), Tz)); // Tuesday 12:00

    [Fact]
    public void Ranges_for_day_are_sorted_by_open_time()
    {
        var ranges = OpeningSchedule.RangesFor(Monday, DayOfWeek.Monday);
        Assert.Equal([(new TimeOnly(11, 0), new TimeOnly(15, 0)), (new TimeOnly(18, 0), new TimeOnly(23, 0))], ranges);
    }
}
