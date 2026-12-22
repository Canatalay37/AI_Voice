using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.API.Middleware;

/// <summary>
/// Runs after the token is validated. A signed token is not enough on its own: the user (and, for a restaurant
/// owner, the restaurant) must still be active, so deactivating takes effect immediately. For a restaurant owner
/// the restaurant from the token becomes the request's tenant, which drives the database's tenant filter.
/// </summary>
public sealed class CurrentUserMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context, IAppDbContext db, ITenantContext tenant)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var ct = context.RequestAborted;
        Guid.TryParse(context.User.FindFirst(AuthClaims.UserId)?.Value, out var userId);
        var user = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.IsActive)
            .Select(u => new { u.Role, u.TenantId })
            .FirstOrDefaultAsync(ct);

        var valid = user is not null
                    && (user.Role != UserRole.RestaurantOwner
                        || await db.Tenants.AnyAsync(t => t.Id == user.TenantId && t.IsActive, ct));
        if (!valid)
        {
            await ProblemWriter.WriteAsync(context, StatusCodes.Status401Unauthorized,
                "Oturum geçersiz, lütfen tekrar giriş yapın.", ErrorCodes.Unauthorized);
            return;
        }

        if (user!.Role == UserRole.RestaurantOwner) tenant.Set(user.TenantId!.Value);
        await next(context);
    }
}
