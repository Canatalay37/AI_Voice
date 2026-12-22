using Microsoft.AspNetCore.Authorization;
using RestaurantAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Menu;

namespace RestaurantAgent.API.Controllers.Restaurant;

[ApiController]
[Authorize(Roles = nameof(UserRole.RestaurantOwner))]
[Route("api/restaurant/products")]
public sealed class ProductsController(MenuAdminService service) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ProductDto>> List(CancellationToken ct) => service.ListProductsAsync(ct);

    [HttpGet("{id:guid}")]
    public Task<ProductDto> Get(Guid id, CancellationToken ct) => service.GetProductAsync(id, ct);

    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create(ProductRequest request, CancellationToken ct)
    {
        var dto = await service.CreateProductAsync(request, ct);
        return Created($"/api/admin/products/{dto.Id}", dto);
    }

    [HttpPut("{id:guid}")]
    public Task<ProductDto> Update(Guid id, ProductRequest request, CancellationToken ct) =>
        service.UpdateProductAsync(id, request, ct);

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await service.DeleteProductAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/option-groups")]
    public async Task<ActionResult<OptionGroupDto>> CreateOptionGroup(Guid id, OptionGroupRequest request, CancellationToken ct)
    {
        var dto = await service.CreateOptionGroupAsync(id, request, ct);
        return Created($"/api/admin/option-groups/{dto.Id}", dto);
    }
}
