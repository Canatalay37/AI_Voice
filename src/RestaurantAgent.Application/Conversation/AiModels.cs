using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Conversation;

/// <summary>One tool call made during a chat turn, as shown on the dev chat screen.</summary>
public record ToolCallTrace(string Name, string ArgumentsJson, string ResultJson);

public record AiToolCall(string Id, string Name, string ArgumentsJson);

public record AiMessage(MessageRole Role, string? Content, IReadOnlyList<AiToolCall>? ToolCalls = null, string? ToolCallId = null);

public record AiResponse(string? Content, IReadOnlyList<AiToolCall> ToolCalls);
