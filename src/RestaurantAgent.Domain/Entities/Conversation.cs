using RestaurantAgent.Domain.Common;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Domain.Entities;

public class Conversation : Entity, ITenantEntity
{
    public Guid TenantId { get; set; }
    public ConversationChannel Channel { get; set; }
    public ConversationStatus Status { get; set; } = ConversationStatus.Active;
    public Guid? CustomerId { get; set; }
    public string? LanguageCode { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedAt { get; set; }
    public List<ConversationMessage> Messages { get; set; } = [];
    public Cart? Cart { get; set; }
}
