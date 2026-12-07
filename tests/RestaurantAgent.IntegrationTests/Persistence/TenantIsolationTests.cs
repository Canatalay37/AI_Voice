using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.IntegrationTests.Persistence;

[Collection("db")]
public sealed class TenantIsolationTests(MsSqlFixture fixture)
{
    private async Task<(Tenant a, Tenant b, Product colaB, string cs)> ArrangeAsync()
    {
        var cs = fixture.CreateDatabaseConnectionString();
        await using var seed = TestData.CreateDbContext(cs, null);
        var (a, b) = await TestData.SeedTwoTenantsAsync(seed);
        var colaB = await seed.Products.IgnoreQueryFilters().SingleAsync(p => p.TenantId == b.Id);
        return (a, b, colaB, cs);
    }

    [Fact]
    public async Task Query_returns_only_current_tenant_rows()
    {
        var (a, _, colaB, cs) = await ArrangeAsync();
        await using var ctxA = TestData.CreateDbContext(cs, a.Id);
        var products = await ctxA.Products.ToListAsync();
        Assert.NotEmpty(products);
        Assert.All(products, p => Assert.Equal(a.Id, p.TenantId));
        Assert.DoesNotContain(products, p => p.Id == colaB.Id);
    }

    [Fact]
    public async Task New_tenant_entity_gets_current_tenant_id_stamped()
    {
        var (a, _, _, cs) = await ArrangeAsync();
        await using var ctxA = TestData.CreateDbContext(cs, a.Id);
        ctxA.Categories.Add(new Category { Name = "Tatlı" });
        await ctxA.SaveChangesAsync();
        Assert.Equal(a.Id, (await ctxA.Categories.SingleAsync(c => c.Name == "Tatlı")).TenantId);
    }

    [Fact]
    public async Task Saving_entity_of_other_tenant_throws()
    {
        var (a, b, _, cs) = await ArrangeAsync();
        await using var ctxA = TestData.CreateDbContext(cs, a.Id);
        ctxA.Categories.Add(new Category { TenantId = b.Id, Name = "X" });
        await Assert.ThrowsAsync<InvalidOperationException>(() => ctxA.SaveChangesAsync());
    }

    [Fact]
    public async Task Find_by_id_of_other_tenant_returns_null()
    {
        var (a, _, colaB, cs) = await ArrangeAsync();
        await using var ctxA = TestData.CreateDbContext(cs, a.Id);
        Assert.Null(await ctxA.Products.FirstOrDefaultAsync(p => p.Id == colaB.Id));
    }
}
