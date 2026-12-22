namespace RestaurantAgent.Application.Auth;

/// <summary>Names of the facts (claims) written into a token.</summary>
public static class AuthClaims
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string Role = "role";
    public const string TenantId = "tenant_id";
}
