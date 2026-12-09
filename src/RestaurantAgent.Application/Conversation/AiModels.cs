using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Conversation;

/// <summary>One tool call made during a chat turn, as shown on the dev chat screen.</summary>
public record ToolCallTrace(string Name, string ArgumentsJson, string ResultJson);

/// <param name="ProviderJson">
/// The tool call exactly as the AI service sent it. Some services add data that must be sent back unchanged
/// on the next request (e.g. Gemini's thought_signature); null for calls created elsewhere.
/// </param>
public record AiToolCall(string Id, string Name, string ArgumentsJson, string? ProviderJson = null);

public record AiMessage(MessageRole Role, string? Content, IReadOnlyList<AiToolCall>? ToolCalls = null, string? ToolCallId = null);

public record AiResponse(string? Content, IReadOnlyList<AiToolCall> ToolCalls);
