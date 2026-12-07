using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class OpeningHour : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public DayOfWeek DayOfWeek { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}
