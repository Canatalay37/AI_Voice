using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.API.Middleware;

/// <summary>
/// For /api/admin requests: reads the tenant from the X-Tenant-Id header (temporary until JWT).
/// Missing/invalid → 400 TENANT_REQUIRED; unknown or inactive tenant → 404.
/// </summary>
public sealed class TenantHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Tenant-Id";

    public async Task InvokeAsync(HttpContext context, ITenantContext tenant, IAppDbContext db)
    {
        if (!context.Request.Path.StartsWithSegments("/api/admin"))
        {
            await next(context);
            return;
        }

        if (!Guid.TryParse(context.Request.Headers[HeaderName], out var tenantId))
        {
            await ProblemWriter.WriteAsync(context, StatusCodes.Status400BadRequest,
                $"{HeaderName} başlığı gerekli.", ErrorCodes.TenantRequired);
            return;
        }

        var exists = await db.Tenants.AnyAsync(t => t.Id == tenantId && t.IsActive, context.RequestAborted);
        if (!exists)
        {
            await ProblemWriter.WriteAsync(context, StatusCodes.Status404NotFound,
                "Restoran bulunamadı.", ErrorCodes.NotFound);
            return;
        }

        tenant.Set(tenantId);
        await next(context);
    }
}
