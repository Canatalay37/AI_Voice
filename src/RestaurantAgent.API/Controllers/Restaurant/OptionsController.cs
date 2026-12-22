using Microsoft.AspNetCore.Authorization;
using RestaurantAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Menu;

namespace RestaurantAgent.API.Controllers.Restaurant;

[ApiController]
[Authorize(Roles = nameof(UserRole.RestaurantOwner))]
[Route("api/restaurant")]
public sealed class OptionsController(MenuAdminService service) : ControllerBase
{
    [HttpPut("option-groups/{id:guid}")]
    public Task<OptionGroupDto> UpdateGroup(Guid id, OptionGroupRequest request, CancellationToken ct) =>
        service.UpdateOptionGroupAsync(id, request, ct);

    [HttpDelete("option-groups/{id:guid}")]
    public async Task<IActionResult> DeleteGroup(Guid id, CancellationToken ct)
    {
        await service.DeleteOptionGroupAsync(id, ct);
        return NoContent();
    }

    [HttpPost("option-groups/{id:guid}/options")]
    public async Task<ActionResult<OptionDto>> CreateOption(Guid id, OptionRequest request, CancellationToken ct)
    {
        var dto = await service.CreateOptionAsync(id, request, ct);
        return Created($"/api/admin/options/{dto.Id}", dto);
    }

    [HttpPut("options/{id:guid}")]
    public Task<OptionDto> UpdateOption(Guid id, OptionRequest request, CancellationToken ct) =>
        service.UpdateOptionAsync(id, request, ct);

    [HttpDelete("options/{id:guid}")]
    public async Task<IActionResult> DeleteOption(Guid id, CancellationToken ct)
    {
        await service.DeleteOptionAsync(id, ct);
        return NoContent();
    }
}
