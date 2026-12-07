namespace RestaurantAgent.Application.Conversation;

/// <summary>One tool call made during a chat turn, as shown on the dev chat screen.</summary>
public record ToolCallTrace(string Name, string ArgumentsJson, string ResultJson);
