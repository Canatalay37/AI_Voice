using System.Net;
using RestaurantAgent.Application.Orders;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Restaurant;

[Collection("db")]
public sealed class OrdersAdminTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private async Task<Guid> PlaceOrderAsync(Tenant t)
    {
        var (conv, summary) = await _s.ReadyCartAsync(t);
        var r = await _s.InScopeAsync<OrderService, ConfirmOrderResult>(t, o => o.ConfirmAsync(conv, summary.Version, CancellationToken.None));
        return r.OrderId;
    }

    private Task<HttpResponseMessage> SetStatus(Tenant t, Guid id, OrderStatus status) =>
        _f.ClientFor(t.Id).PutJsonAsync($"/api/restaurant/orders/{id}/status", new ChangeOrderStatusRequest(status));

    [Fact]
    public async Task List_shows_only_own_tenant_orders()
    {
        var a = await PlaceOrderAsync(_s.Napoli);
        var b = await PlaceOrderAsync(_s.Burger);

        var list = await (await _f.ClientFor(_s.Napoli.Id).GetAsync("/api/restaurant/orders")).ReadAsync<List<OrderDto>>();
        Assert.Equal([a], list.Select(o => o.Id));
        Assert.Equal("Karışık", Assert.Single(list[0].Items).ProductName);

        Assert.Equal(HttpStatusCode.NotFound, (await _f.ClientFor(_s.Napoli.Id).GetAsync($"/api/restaurant/orders/{b}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetStatus(_s.Napoli, b, OrderStatus.Preparing)).StatusCode);
    }

    [Fact]
    public async Task List_filters_by_status_and_local_date()
    {
        await PlaceOrderAsync(_s.Napoli);
        var client = _f.ClientFor(_s.Napoli.Id);
        Assert.Single(await (await client.GetAsync("/api/restaurant/orders?status=Pending&date=2026-12-07")).ReadAsync<List<OrderDto>>());
        Assert.Empty(await (await client.GetAsync("/api/restaurant/orders?status=Ready")).ReadAsync<List<OrderDto>>());
        Assert.Empty(await (await client.GetAsync("/api/restaurant/orders?date=2026-12-06")).ReadAsync<List<OrderDto>>());
    }

    [Fact]
    public async Task Valid_transition_updates_status()
    {
        var id = await PlaceOrderAsync(_s.Napoli);
        var res = await SetStatus(_s.Napoli, id, OrderStatus.Preparing);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal(OrderStatus.Preparing, (await res.ReadAsync<OrderDto>()).Status);
    }

    [Fact]
    public async Task Invalid_transition_returns_409()
    {
        var id = await PlaceOrderAsync(_s.Napoli);
        Assert.Equal(HttpStatusCode.OK, (await SetStatus(_s.Napoli, id, OrderStatus.Ready)).StatusCode);
        var res = await SetStatus(_s.Napoli, id, OrderStatus.Confirmed);
        Assert.Equal(HttpStatusCode.Conflict, res.StatusCode);
        Assert.Equal("INVALID_STATUS_TRANSITION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Pickup_cannot_go_out_for_delivery()
    {
        var id = await PlaceOrderAsync(_s.Burger);
        Assert.Equal(HttpStatusCode.Conflict, (await SetStatus(_s.Burger, id, OrderStatus.OutForDelivery)).StatusCode);
    }

    [Fact]
    public async Task Active_filter_returns_only_unfinished_orders()
    {
        // The panel polls this every 10 s; it must not download the whole order history.
        var open = await PlaceOrderAsync(_s.Napoli);
        var done = await PlaceOrderAsync(_s.Napoli);
        Assert.Equal(HttpStatusCode.OK, (await SetStatus(_s.Napoli, done, OrderStatus.Completed)).StatusCode);

        var list = await (await _f.ClientFor(_s.Napoli.Id).GetAsync("/api/restaurant/orders?active=true")).ReadAsync<List<OrderDto>>();
        Assert.Equal([open], list.Select(o => o.Id));
    }
}
