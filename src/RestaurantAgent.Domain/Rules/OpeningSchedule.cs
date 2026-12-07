using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Domain.Rules;

public static class OpeningSchedule
{
    /// <summary>
    /// True when local time (in <paramref name="timeZoneId"/>) falls in any range of today,
    /// or in the after-midnight tail of an overnight range (ClosesAt &lt;= OpensAt) that started yesterday.
    /// Close time is exclusive.
    /// </summary>
    public static bool IsOpen(IReadOnlyCollection<OpeningHour> hours, DateTimeOffset utcNow, string timeZoneId)
    {
        var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        var local = TimeZoneInfo.ConvertTime(utcNow, tz);
        var t = TimeOnly.FromDateTime(local.DateTime);
        var today = local.DayOfWeek;
        var yesterday = (DayOfWeek)(((int)today + 6) % 7);

        foreach (var h in hours)
        {
            var overnight = h.ClosesAt <= h.OpensAt;
            if (h.DayOfWeek == today)
            {
                if (overnight ? t >= h.OpensAt : t >= h.OpensAt && t < h.ClosesAt) return true;
            }
            else if (h.DayOfWeek == yesterday && overnight && t < h.ClosesAt)
            {
                return true;
            }
        }
        return false;
    }

    public static IReadOnlyList<(TimeOnly Opens, TimeOnly Closes)> RangesFor(IReadOnlyCollection<OpeningHour> hours, DayOfWeek day) =>
        hours.Where(h => h.DayOfWeek == day)
            .OrderBy(h => h.OpensAt)
            .Select(h => (h.OpensAt, h.ClosesAt))
            .ToList();
}
