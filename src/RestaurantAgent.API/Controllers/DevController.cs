using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.API.Controllers;

[ApiController]
[DevelopmentOnly]
[Route("api/dev")]
public sealed class DevController(IAppDbContext db) : ControllerBase
{
    public record DevTenantDto(Guid Id, string Name, string Slug);

    [HttpGet("tenants")]
    public async Task<IReadOnlyList<DevTenantDto>> Tenants(CancellationToken ct) =>
        await db.Tenants.IgnoreQueryFilters().Where(t => t.IsActive).OrderBy(t => t.Name)
            .Select(t => new DevTenantDto(t.Id, t.Name, t.Slug)).ToListAsync(ct);
}
