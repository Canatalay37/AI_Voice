using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Auth;

public record IssuedToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Creates the signed login token (JWT) a user sends with every request.</summary>
public interface ITokenService
{
    IssuedToken Issue(User user);
}
