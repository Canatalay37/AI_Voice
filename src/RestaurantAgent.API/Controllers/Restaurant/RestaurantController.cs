using Microsoft.AspNetCore.Authorization;
using RestaurantAgent.Domain.Enums;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Application.Restaurant;

namespace RestaurantAgent.API.Controllers.Restaurant;

[ApiController]
[Authorize(Roles = nameof(UserRole.RestaurantOwner))]
[Route("api/restaurant/restaurant")]
public sealed class RestaurantController(RestaurantInfoService service) : ControllerBase
{
    [HttpGet]
    public Task<RestaurantAdminDto> Get(CancellationToken ct) => service.GetAdminAsync(ct);

    [HttpPut]
    public Task<RestaurantAdminDto> Update(RestaurantUpdateRequest request, CancellationToken ct) =>
        service.UpdateAdminAsync(request, ct);
}
