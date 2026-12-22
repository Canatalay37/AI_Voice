namespace RestaurantAgent.Infrastructure.Auth;

/// <summary>"Jwt" config section. SigningKey comes from user-secrets or an environment variable, never the repo.</summary>
public sealed class JwtOptions
{
    public const string Section = "Jwt";
    public const int MinKeyBytes = 32;

    public string Issuer { get; set; } = "restaurant-agent";
    public string Audience { get; set; } = "restaurant-agent";
    public string SigningKey { get; set; } = "";
    public int LifetimeHours { get; set; } = 8;
}
