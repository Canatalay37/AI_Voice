namespace RestaurantAgent.Application.Conversation;

/// <summary>Chat completion with function calling. OpenAI in production, a scripted fake in tests.</summary>
public interface IAiChatClient
{
    Task<AiResponse> CompleteAsync(IReadOnlyList<AiMessage> messages, IReadOnlyList<ToolDefinition> tools, CancellationToken ct);
}
