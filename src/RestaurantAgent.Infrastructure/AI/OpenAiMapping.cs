using OpenAI.Chat;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Infrastructure.AI;

/// <summary>Pure mapping between the engine's AI models and the OpenAI SDK types.</summary>
public static class OpenAiMapping
{
    public static List<ChatMessage> ToChatMessages(IReadOnlyList<AiMessage> messages) =>
        messages.Select(ToChatMessage).ToList();

    public static List<ChatTool> ToChatTools(IReadOnlyList<ToolDefinition> tools) =>
        tools.Select(t => ChatTool.CreateFunctionTool(t.Name, t.Description, BinaryData.FromString(t.ParametersJsonSchema))).ToList();

    public static AiResponse FromCompletion(ChatCompletion completion)
    {
        var text = string.Concat(completion.Content.Where(p => p.Kind == ChatMessageContentPartKind.Text).Select(p => p.Text));
        var calls = completion.ToolCalls
            .Where(c => c.Kind == ChatToolCallKind.Function)
            .Select(c => new AiToolCall(c.Id, c.FunctionName, c.FunctionArguments.ToString()))
            .ToList();
        return new AiResponse(string.IsNullOrEmpty(text) ? null : text, calls);
    }

    private static ChatMessage ToChatMessage(AiMessage m)
    {
        switch (m.Role)
        {
            case MessageRole.System:
                return new SystemChatMessage(m.Content ?? "");
            case MessageRole.User:
                return new UserChatMessage(m.Content ?? "");
            case MessageRole.Tool:
                return new ToolChatMessage(m.ToolCallId ?? throw new InvalidOperationException("Tool message without ToolCallId."), m.Content ?? "");
            case MessageRole.Assistant when m.ToolCalls is { Count: > 0 }:
                var assistant = new AssistantChatMessage(m.ToolCalls.Select(c =>
                    ChatToolCall.CreateFunctionToolCall(c.Id, c.Name, BinaryData.FromString(c.ArgumentsJson))));
                if (!string.IsNullOrEmpty(m.Content)) assistant.Content.Add(ChatMessageContentPart.CreateTextPart(m.Content));
                return assistant;
            case MessageRole.Assistant:
                return new AssistantChatMessage(m.Content ?? "");
            default:
                throw new ArgumentOutOfRangeException(nameof(m), m.Role, null);
        }
    }
}
