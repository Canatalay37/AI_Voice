using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestaurantAgent.Application.Orders;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.API.Controllers.Restaurant;

[ApiController]
[Authorize(Roles = nameof(UserRole.RestaurantOwner))]
[Route("api/restaurant/orders")]
public sealed class OrdersController(OrderService service) : ControllerBase
{
    /// <param name="status">Optional status filter.</param>
    /// <param name="date">Optional day (yyyy-MM-dd) in the restaurant's time zone.</param>
    /// <param name="active">true = only unfinished orders, of any day (what the live order board polls).</param>
    [HttpGet]
    public Task<IReadOnlyList<OrderDto>> List([FromQuery] OrderStatus? status, [FromQuery] DateOnly? date,
        [FromQuery] bool active, CancellationToken ct) =>
        service.ListAsync(status, date, active, ct);

    [HttpGet("{id:guid}")]
    public Task<OrderDto> Get(Guid id, CancellationToken ct) => service.GetAsync(id, ct);

    [HttpPut("{id:guid}/status")]
    public Task<OrderDto> ChangeStatus(Guid id, ChangeOrderStatusRequest request, CancellationToken ct) =>
        service.ChangeStatusAsync(id, request.Status, ct);
}
