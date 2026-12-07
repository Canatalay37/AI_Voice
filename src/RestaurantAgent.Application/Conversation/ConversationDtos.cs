using RestaurantAgent.Application.Cart;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Conversation;

public record StartConversationResult(Guid ConversationId, string Greeting);

public record ChatTurnResult(string Reply, IReadOnlyList<ToolCallTrace> ToolCalls, CartSummary Cart, int? OrderNumber, ConversationStatus Status);

/// <summary>Only user messages and assistant messages with text.</summary>
public record ChatMessageDto(string Role, string Content, DateTimeOffset CreatedAt);

public record ConversationDto(
    Guid Id, Guid TenantId, string TenantName, ConversationStatus Status,
    IReadOnlyList<ChatMessageDto> Messages, CartSummary Cart, int? OrderNumber);
