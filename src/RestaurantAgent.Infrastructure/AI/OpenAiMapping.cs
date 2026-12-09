using System.ClientModel.Primitives;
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
            .Select(c => new AiToolCall(c.Id, c.FunctionName, c.FunctionArguments.ToString(),
                ModelReaderWriter.Write(c).ToString()))
            .ToList();
        return new AiResponse(string.IsNullOrEmpty(text) ? null : text, calls);
    }

    /// <summary>Rebuilds the call from the service's own JSON when we have it, so extra fields go back unchanged.</summary>
    private static ChatToolCall ToChatToolCall(AiToolCall c) =>
        c.ProviderJson is not null
            ? ModelReaderWriter.Read<ChatToolCall>(BinaryData.FromString(c.ProviderJson))!
            : ChatToolCall.CreateFunctionToolCall(c.Id, c.Name, BinaryData.FromString(c.ArgumentsJson));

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
                var assistant = new AssistantChatMessage(m.ToolCalls.Select(ToChatToolCall));
                if (!string.IsNullOrEmpty(m.Content)) assistant.Content.Add(ChatMessageContentPart.CreateTextPart(m.Content));
                return assistant;
            case MessageRole.Assistant:
                return new AssistantChatMessage(m.Content ?? "");
            default:
                throw new ArgumentOutOfRangeException(nameof(m), m.Role, null);
        }
    }
}
