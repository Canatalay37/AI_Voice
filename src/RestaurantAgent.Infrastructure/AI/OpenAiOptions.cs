namespace RestaurantAgent.Infrastructure.AI;

/// <summary>"OpenAI" config section. ApiKey comes from user-secrets, never the repo.</summary>
public sealed class OpenAiOptions
{
    public const string Section = "OpenAI";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";

    /// <summary>
    /// Optional OpenAI-compatible base URL (e.g. GitHub Models: https://models.github.ai/inference).
    /// Empty = api.openai.com.
    /// </summary>
    public string Endpoint { get; set; } = "";
}
