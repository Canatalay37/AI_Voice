using System.Net;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.IntegrationTests.Admin;

[Collection("db")]
public sealed class MenuAdminTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Tenant _a = null!, _b = null!;
    private Product _colaA = null!;
    private Category _catA = null!, _catB = null!;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        await _f.WithDbAsync(async ctx =>
        {
            (_a, _b) = await TestData.SeedTwoTenantsAsync(ctx);
            _colaA = await ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.TenantId == _a.Id);
            _catA = await ctx.Categories.IgnoreQueryFilters().SingleAsync(c => c.TenantId == _a.Id);
            _catB = await ctx.Categories.IgnoreQueryFilters().SingleAsync(c => c.TenantId == _b.Id);
        });
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private ProductRequest NewProduct(Guid categoryId, string name = "Ayran") =>
        new(categoryId, name, null, 25m, true, 2);

    [Fact]
    public async Task Missing_tenant_header_returns_400_with_code()
    {
        var res = await _f.CreateClient().GetAsync("/api/admin/categories");
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("TENANT_REQUIRED", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Unknown_tenant_returns_404()
    {
        var res = await _f.ClientFor(Guid.NewGuid()).GetAsync("/api/admin/categories");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Create_then_list_product_in_same_tenant()
    {
        var client = _f.ClientFor(_a.Id);
        var created = await client.PostJsonAsync("/api/admin/products", NewProduct(_catA.Id));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var dto = await created.ReadAsync<ProductDto>();
        Assert.Equal("Ayran", dto.Name);

        var list = await (await client.GetAsync("/api/admin/products")).ReadAsync<List<ProductDto>>();
        Assert.Contains(list, p => p.Id == dto.Id);
        Assert.DoesNotContain(list, p => p.BasePrice == 45m); // B's Kola
    }

    [Fact]
    public async Task Tenant_B_cannot_get_update_or_delete_A_product()
    {
        var clientB = _f.ClientFor(_b.Id);
        var url = $"/api/admin/products/{_colaA.Id}";
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.GetAsync(url)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.PutJsonAsync(url, NewProduct(_catB.Id, "Hack"))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await clientB.DeleteAsync(url)).StatusCode);

        var cola = await _f.WithDbAsync(ctx => ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == _colaA.Id));
        Assert.Equal("Kola", cola.Name);
        Assert.True(cola.IsActive);
    }

    [Fact]
    public async Task Product_with_category_of_other_tenant_rejected()
    {
        var res = await _f.ClientFor(_a.Id).PostJsonAsync("/api/admin/products", NewProduct(_catB.Id));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Delete_product_is_soft()
    {
        var client = _f.ClientFor(_a.Id);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/admin/products/{_colaA.Id}")).StatusCode);

        var list = await (await client.GetAsync("/api/admin/products")).ReadAsync<List<ProductDto>>();
        Assert.DoesNotContain(list, p => p.Id == _colaA.Id);

        var cola = await _f.WithDbAsync(ctx => ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == _colaA.Id));
        Assert.False(cola.IsActive);
    }

    [Fact]
    public async Task Required_group_with_min_zero_rejected()
    {
        var res = await _f.ClientFor(_a.Id).PostJsonAsync(
            $"/api/admin/products/{_colaA.Id}/option-groups", new OptionGroupRequest("Boy", true, 0, 1, 1));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Option_group_and_option_created_and_listed_with_product()
    {
        var client = _f.ClientFor(_a.Id);
        var groupRes = await client.PostJsonAsync(
            $"/api/admin/products/{_colaA.Id}/option-groups", new OptionGroupRequest("Boy", true, 1, 1, 1));
        Assert.Equal(HttpStatusCode.Created, groupRes.StatusCode);
        var group = await groupRes.ReadAsync<OptionGroupDto>();

        var optRes = await client.PostJsonAsync(
            $"/api/admin/option-groups/{group.Id}/options", new OptionRequest("Büyük", 10m, true, 1));
        Assert.Equal(HttpStatusCode.Created, optRes.StatusCode);

        var product = await (await client.GetAsync($"/api/admin/products/{_colaA.Id}")).ReadAsync<ProductDto>();
        Assert.Equal("Büyük", Assert.Single(Assert.Single(product.OptionGroups).Options).Name);
    }

    [Fact]
    public async Task Update_opening_hours_replaces_all_rows()
    {
        var client = _f.ClientFor(_a.Id);
        var current = await (await client.GetAsync("/api/admin/restaurant")).ReadAsync<RestaurantAdminDto>();

        RestaurantUpdateRequest With(params OpeningHourDto[] hours) => new(
            current.Name, current.Phone, current.Address, current.TimeZone, current.AcceptsDelivery,
            current.AcceptsPickup, current.DeliveryFee, current.MinOrderAmount, hours);

        var three = With(
            new(DayOfWeek.Monday, new(9, 0), new(10, 0)),
            new(DayOfWeek.Tuesday, new(9, 0), new(10, 0)),
            new(DayOfWeek.Wednesday, new(9, 0), new(10, 0)));
        Assert.Equal(HttpStatusCode.OK, (await client.PutJsonAsync("/api/admin/restaurant", three)).StatusCode);

        var two = With(
            new(DayOfWeek.Monday, new(11, 0), new(15, 0)),
            new(DayOfWeek.Monday, new(18, 0), new(23, 0)));
        Assert.Equal(HttpStatusCode.OK, (await client.PutJsonAsync("/api/admin/restaurant", two)).StatusCode);

        var after = await (await client.GetAsync("/api/admin/restaurant")).ReadAsync<RestaurantAdminDto>();
        Assert.Equal(2, after.OpeningHours.Count);
        Assert.All(after.OpeningHours, h => Assert.Equal(DayOfWeek.Monday, h.Day));

        var otherTenantHours = await _f.WithDbAsync(ctx => ctx.OpeningHours.IgnoreQueryFilters().CountAsync(h => h.TenantId == _b.Id));
        Assert.Equal(0, otherTenantHours);
    }
}
