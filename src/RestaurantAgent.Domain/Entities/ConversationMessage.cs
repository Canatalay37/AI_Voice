using RestaurantAgent.Domain.Common;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Domain.Entities;

public class ConversationMessage : Entity
{
    public Guid ConversationId { get; set; }
    public int Sequence { get; set; }
    public MessageRole Role { get; set; }
    public string? Content { get; set; }
    public string? ToolCallsJson { get; set; }
    public string? ToolCallId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}
