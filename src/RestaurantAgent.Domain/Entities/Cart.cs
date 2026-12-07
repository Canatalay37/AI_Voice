using RestaurantAgent.Domain.Common;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Domain.Entities;

public class Cart : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public Guid ConversationId { get; set; }
    public int Version { get; set; }
    public OrderType? OrderType { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public string? DeliveryAddress { get; set; }
    public string? CustomerNote { get; set; }
    public int? LastSummaryVersion { get; set; }
    public string? LastSummaryHash { get; set; }
    public List<CartItem> Items { get; set; } = [];
}
