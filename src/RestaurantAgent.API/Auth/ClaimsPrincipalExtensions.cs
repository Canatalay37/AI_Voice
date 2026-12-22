using System.Security.Claims;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;

namespace RestaurantAgent.API;

public static class ClaimsPrincipalExtensions
{
    /// <summary>The logged-in user's id from the token's "sub" claim.</summary>
    public static Guid CurrentUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(AuthClaims.UserId), out var id)
            ? id
            : throw new AppException(ErrorCodes.Unauthorized, "Oturum geçersiz, lütfen tekrar giriş yapın.", 401);
}
