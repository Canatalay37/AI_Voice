using System.Net;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.IntegrationTests.Auth;

[Collection("db")]
public sealed class RestaurantAccessTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Tenant _a = null!, _b = null!;
    private Product _colaB = null!;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        await _f.WithDbAsync(async ctx =>
        {
            (_a, _b) = await TestData.SeedTwoTenantsAsync(ctx);
            _colaB = await ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.TenantId == _b.Id);
        });
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task No_token_is_401()
    {
        var res = await _f.CreateClient().GetAsync("/api/restaurant/categories");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("UNAUTHORIZED", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Admin_token_is_403_on_restaurant_routes()
    {
        var res = await (await _f.AdminClientAsync()).GetAsync("/api/restaurant/categories");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("FORBIDDEN", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Owner_sees_only_own_tenant()
    {
        var clientA = _f.ClientFor(_a.Id);
        var products = await (await clientA.GetAsync("/api/restaurant/products")).ReadAsync<List<ProductDto>>();
        Assert.NotEmpty(products);
        Assert.DoesNotContain(products, p => p.Id == _colaB.Id);

        var url = $"/api/restaurant/products/{_colaB.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientA.DeleteAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Old_admin_routes_are_gone() =>
        Assert.Equal(HttpStatusCode.NotFound, (await _f.ClientFor(_a.Id).GetAsync("/api/admin/categories")).StatusCode);

    [Fact]
    public async Task Deactivated_tenant_token_is_rejected()
    {
        var client = _f.ClientFor(_a.Id);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/restaurant/categories")).StatusCode);
        await _f.WithDbAsync(async ctx =>
        {
            (await ctx.Tenants.SingleAsync(t => t.Id == _a.Id)).IsActive = false;
            await ctx.SaveChangesAsync();
        });
        var res = await client.GetAsync("/api/restaurant/categories");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("UNAUTHORIZED", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Deactivated_user_token_is_rejected()
    {
        var client = _f.ClientFor(_a.Id);
        await _f.WithDbAsync(async ctx =>
        {
            (await ctx.Users.SingleAsync(u => u.TenantId == _a.Id)).IsActive = false;
            await ctx.SaveChangesAsync();
        });
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/restaurant/categories")).StatusCode);
    }

    [Fact]
    public async Task X_Tenant_Id_header_is_ignored()
    {
        var client = _f.ClientFor(_a.Id);
        client.DefaultRequestHeaders.Add("X-Tenant-Id", _b.Id.ToString());
        var products = await (await client.GetAsync("/api/restaurant/products")).ReadAsync<List<ProductDto>>();
        Assert.All(products, p => Assert.NotEqual(_colaB.Id, p.Id));
        Assert.NotEmpty(products);
    }
}
