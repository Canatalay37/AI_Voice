using RestaurantAgent.Domain.Common;

namespace RestaurantAgent.Domain.Entities;

public class Tenant : Entity
{
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public string Currency { get; set; } = "TRY";
    public string TimeZone { get; set; } = "Europe/Istanbul";
    public bool IsActive { get; set; } = true;
    public bool AcceptsDelivery { get; set; }
    public bool AcceptsPickup { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal MinOrderAmount { get; set; }
    public int LastOrderNumber { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<OpeningHour> OpeningHours { get; set; } = [];
}
