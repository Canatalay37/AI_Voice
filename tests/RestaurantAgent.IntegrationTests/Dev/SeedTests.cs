using System.Net;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Infrastructure.Persistence;

namespace RestaurantAgent.IntegrationTests.Dev;

[Collection("db")]
public sealed class SeedTests(MsSqlFixture db)
{
    public record DevTenant(Guid Id, string Name, string Slug);

    [Fact]
    public async Task Seeder_creates_two_tenants_with_menus()
    {
        await using var ctx = TestData.CreateDbContext(db.CreateDatabaseConnectionString(), null);
        await DevSeeder.SeedAsync(ctx, CancellationToken.None);

        var tenants = await ctx.Tenants.ToListAsync();
        Assert.Equal(2, tenants.Count);
        var napoli = tenants.Single(t => t.Slug == "napoli-pizza");
        var burger = tenants.Single(t => t.Slug == "burger-duragi");
        Assert.Equal(8, await ctx.Products.IgnoreQueryFilters().CountAsync(p => p.TenantId == napoli.Id));
        Assert.Equal(5, await ctx.Products.IgnoreQueryFilters().CountAsync(p => p.TenantId == burger.Id));
        Assert.False(burger.AcceptsDelivery);
        Assert.True(await ctx.OpeningHours.IgnoreQueryFilters()
            .AnyAsync(h => h.TenantId == burger.Id && h.ClosesAt < h.OpensAt)); // overnight hours
        Assert.False((await ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.Name == "Sufle")).IsAvailable);
    }

    [Fact]
    public async Task Seeder_is_idempotent()
    {
        await using var ctx = TestData.CreateDbContext(db.CreateDatabaseConnectionString(), null);
        await DevSeeder.SeedAsync(ctx, CancellationToken.None);
        await DevSeeder.SeedAsync(ctx, CancellationToken.None);
        Assert.Equal(2, await ctx.Tenants.CountAsync());
    }

    [Fact]
    public async Task Dev_tenants_endpoint_lists_both()
    {
        await using var f = new ApiFactory(db);
        await f.WithDbAsync(ctx => DevSeeder.SeedAsync(ctx, CancellationToken.None));

        var res = await f.CreateClient().GetAsync("/api/dev/tenants");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var tenants = await res.ReadAsync<List<DevTenant>>();
        Assert.Equal(["burger-duragi", "napoli-pizza"], tenants.Select(t => t.Slug).Order());
    }

    [Fact]
    public async Task Dev_tenants_endpoint_absent_in_production()
    {
        await using var f = new ApiFactory(db, "Production");
        var res = await f.CreateClient().GetAsync("/api/dev/tenants");
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
