using Microsoft.AspNetCore.Authorization;
using RestaurantAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Menu;

namespace RestaurantAgent.API.Controllers.Restaurant;

[ApiController]
[Authorize(Roles = nameof(UserRole.RestaurantOwner))]
[Route("api/restaurant/categories")]
public sealed class CategoriesController(MenuAdminService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<CategoryDto>> List(CancellationToken ct) => service.ListCategoriesAsync(ct);

    [HttpPost]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest request, CancellationToken ct)
    {
        var dto = await service.CreateCategoryAsync(request, ct);
        return Created($"/api/admin/categories/{dto.Id}", dto);
    }

    [HttpPut("{id:guid}")]
    public Task<CategoryDto> Update(Guid id, CategoryRequest request, CancellationToken ct) =>
        service.UpdateCategoryAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteCategoryAsync(id, ct);
        return NoContent();
    }
}
