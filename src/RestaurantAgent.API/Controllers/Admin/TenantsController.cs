using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Admin;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.API.Controllers.Admin;

[ApiController]
[Authorize(Roles = nameof(UserRole.Admin))]
[Route("api/admin/tenants")]
public sealed class TenantsController(TenantAdminService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<TenantSummaryDto>> List(CancellationToken ct) => service.ListAsync(ct);

    [HttpPost]
    public async Task<ActionResult<TenantSummaryDto>> Create(CreateTenantRequest request, CancellationToken ct)
    {
        var dto = await service.CreateAsync(request, ct);
        return Created($"/api/admin/tenants/{dto.Id}", dto);
    }

    [HttpPut("{id:guid}/status")]
    public Task<TenantSummaryDto> SetStatus(Guid id, SetTenantStatusRequest request, CancellationToken ct) =>
        service.SetStatusAsync(id, request.IsActive, ct);
}
