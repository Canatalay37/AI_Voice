using System.Net;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Infrastructure.Auth;
using RestaurantAgent.Infrastructure.Persistence;
using System.Text.Json;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Dev;

[Collection("db")]
public sealed class SeedTests(MsSqlFixture db)
{
    public record DevTenant(Guid Id, string Name, string Slug);

    [Fact]
    public async Task Seeder_creates_two_tenants_with_menus()
    {
        await using var ctx = TestData.CreateDbContext(db.CreateDatabaseConnectionString(), null);
        await DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None);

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
        await DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None);
        await DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None);
        Assert.Equal(2, await ctx.Tenants.CountAsync());
    }

    [Fact]
    public async Task Dev_tenants_endpoint_lists_both()
    {
        await using var f = new ApiFactory(db);
        await f.WithDbAsync(ctx => DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None));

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

    [Fact]
    public async Task Seeder_creates_owner_accounts()
    {
        await using var f = new ApiFactory(db);
        await f.WithDbAsync(ctx => DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None));

        var owners = await f.WithDbAsync(ctx => ctx.Users.Where(u => u.Role == UserRole.RestaurantOwner).ToListAsync());
        Assert.Equal(["owner@burger-duragi.test", "owner@napoli-pizza.test"], owners.Select(o => o.Email).Order());

        var client = await f.LoginAsync("owner@napoli-pizza.test", "Owner123!");
        var me = await (await client.GetAsync("/api/auth/me")).ReadAsync<JsonElement>();
        Assert.Equal("Napoli Pizza", me.GetProperty("tenantName").GetString());
    }

    [Fact]
    public async Task Seeder_adds_missing_owner_accounts_to_existing_seed()
    {
        // A database seeded before owner accounts existed: restaurants present, no users.
        await using var ctx = TestData.CreateDbContext(db.CreateDatabaseConnectionString(), null);
        await DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None);
        ctx.Users.RemoveRange(ctx.Users);
        await ctx.SaveChangesAsync();

        await DevSeeder.SeedAsync(ctx, new PasswordService(), "Owner123!", CancellationToken.None);

        Assert.Equal(2, await ctx.Tenants.CountAsync());
        Assert.Equal(["owner@burger-duragi.test", "owner@napoli-pizza.test"],
            (await ctx.Users.Select(u => u.Email).ToListAsync()).Order());
    }
}
