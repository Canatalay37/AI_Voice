using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Infrastructure.Persistence;
using RestaurantAgent.Infrastructure.Tenancy;

namespace RestaurantAgent.IntegrationTests;

public static class TestData
{
    public static AppDbContext CreateDbContext(string connectionString, Guid? tenantId)
    {
        var tenant = new TenantContext();
        if (tenantId is { } id) tenant.Set(id);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(connectionString).Options;
        var db = new AppDbContext(options, tenant);
        db.Database.Migrate();
        return db;
    }

    public static Tenant NewTenant(string name, string slug) => new()
    {
        Name = name,
        Slug = slug,
        Currency = "TRY",
        TimeZone = "Europe/Istanbul",
        IsActive = true,
        AcceptsDelivery = true,
        AcceptsPickup = true,
        DeliveryFee = 30,
        MinOrderAmount = 0,
    };

    /// <summary>Two tenants, each with an "İçecekler" category and a same-named "Kola" product (A: 40, B: 45).</summary>
    public static async Task<(Tenant A, Tenant B)> SeedTwoTenantsAsync(AppDbContext db)
    {
        var a = NewTenant("Napoli Pizza", $"a-{Guid.NewGuid():N}");
        var b = NewTenant("Burger Durağı", $"b-{Guid.NewGuid():N}");
        foreach (var (t, price) in new[] { (a, 40m), (b, 45m) })
        {
            var cat = new Category { TenantId = t.Id, Name = "İçecekler", SortOrder = 1, IsActive = true };
            cat.Products.Add(new Product
            {
                TenantId = t.Id, CategoryId = cat.Id, Name = "Kola", BasePrice = price,
                IsAvailable = true, IsActive = true, SortOrder = 1,
            });
            db.Tenants.Add(t);
            db.Categories.Add(cat);
        }
        await db.SaveChangesAsync();
        return (a, b);
    }
}
