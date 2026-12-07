namespace RestaurantAgent.Infrastructure.AI;

/// <summary>"OpenAI" config section. ApiKey comes from user-secrets, never the repo.</summary>
public sealed class OpenAiOptions
{
    public const string Section = "OpenAI";
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "";
}
