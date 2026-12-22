using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Infrastructure.Persistence;

/// <summary>
/// Development-only sample data: two restaurants, each with an owner account. On an empty database it creates
/// everything; on an existing one it only adds missing owner accounts for the sample restaurants (databases seeded
/// before login existed).
/// </summary>
public static class DevSeeder
{
    private static readonly string[] SampleSlugs = ["napoli-pizza", "burger-duragi"];

    /// <param name="ownerPassword">Password for the sample owner accounts (owner@&lt;slug&gt;.test); local development only.</param>
    public static async Task SeedAsync(AppDbContext db, IPasswordService passwords, string ownerPassword, CancellationToken ct)
    {
        var tenants = await db.Tenants.AnyAsync(ct)
            ? await db.Tenants.Where(t => SampleSlugs.Contains(t.Slug)).ToListAsync(ct)
            : AddSampleRestaurants(db);

        foreach (var tenant in tenants)
        {
            var email = $"owner@{tenant.Slug}.test";
            if (await db.Users.AnyAsync(u => u.Email == email, ct)) continue;
            db.Users.Add(new User
            {
                Email = email,
                PasswordHash = passwords.Hash(ownerPassword),
                Role = UserRole.RestaurantOwner,
                TenantId = tenant.Id,
            });
        }
        await db.SaveChangesAsync(ct);
    }

    private static List<Tenant> AddSampleRestaurants(AppDbContext db)
    {
        var tenants = new List<Tenant> { Napoli(db), Burger(db) };
        db.Tenants.AddRange(tenants);
        return tenants;
    }

    private static Tenant Napoli(AppDbContext db)
    {
        var t = new Tenant
        {
            Name = "Napoli Pizza", Slug = "napoli-pizza", Phone = "+902120000001", Address = "Örnek Mah. Pizza Sok. No:1, İstanbul",
            AcceptsDelivery = true, AcceptsPickup = true, DeliveryFee = 30, MinOrderAmount = 200,
        };
        foreach (var day in Enum.GetValues<DayOfWeek>())
            t.OpeningHours.Add(Hours(t, day, 11, 0, 23, 0));

        var m = new MenuBuilder(db, t);
        var pizzas = m.Category("Pizzalar", 1);
        foreach (var (name, price, desc, i) in new[]
                 {
                     ("Margarita", 220m, "Domates sosu, mozzarella, fesleğen", 1),
                     ("Karışık", 260m, "Sucuk, salam, mantar, biber, zeytin", 2),
                     ("Sucuklu", 250m, "Bol sucuk ve mozzarella", 3),
                 })
        {
            var p = m.Product(pizzas, name, price, i, desc);
            m.Group(p, "Boy", required: true, min: 1, max: 1, sort: 1,
                ("Küçük", 0), ("Orta", 40), ("Büyük", 80));
            m.Group(p, "Ekstralar", required: false, min: 0, max: 3, sort: 2,
                ("Ekstra Peynir", 25), ("Mantar", 15), ("Zeytin", 10));
        }

        var drinks = m.Category("İçecekler", 2);
        m.Product(drinks, "Kola", 40, 1);
        m.Product(drinks, "Ayran", 25, 2);
        m.Product(drinks, "Su", 15, 3);

        var desserts = m.Category("Tatlılar", 3);
        m.Product(desserts, "Tiramisu", 90, 1);
        m.Product(desserts, "Sufle", 110, 2).IsAvailable = false;
        return t;
    }

    private static Tenant Burger(AppDbContext db)
    {
        var t = new Tenant
        {
            Name = "Burger Durağı", Slug = "burger-duragi", Phone = "+902120000002", Address = "Örnek Mah. Burger Cad. No:2, İstanbul",
            AcceptsDelivery = false, AcceptsPickup = true, DeliveryFee = 0, MinOrderAmount = 0,
        };
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday })
            t.OpeningHours.Add(Hours(t, day, 12, 0, 0, 0));
        foreach (var day in new[] { DayOfWeek.Friday, DayOfWeek.Saturday })
            t.OpeningHours.Add(Hours(t, day, 18, 0, 2, 0));
        t.OpeningHours.Add(Hours(t, DayOfWeek.Sunday, 12, 0, 22, 0));

        var m = new MenuBuilder(db, t);
        var burgers = m.Category("Burgerler", 1);
        foreach (var (name, price, i) in new[] { ("Klasik", 210m, 1), ("Cheeseburger", 240m, 2) })
        {
            var p = m.Product(burgers, name, price, i);
            m.Group(p, "Pişirme", required: true, min: 1, max: 1, sort: 1,
                ("Az pişmiş", 0), ("Orta", 0), ("İyi pişmiş", 0));
            m.Group(p, "Ekstralar", required: false, min: 0, max: 2, sort: 2,
                ("Ekstra Peynir", 30), ("Bacon", 45));
        }

        var sides = m.Category("Yan Ürünler", 2);
        m.Product(sides, "Patates", 70, 1);
        m.Product(sides, "Soğan Halkası", 80, 2);

        var drinks = m.Category("İçecekler", 3);
        m.Product(drinks, "Kola", 45, 1);
        return t;
    }

    private static OpeningHour Hours(Tenant t, DayOfWeek day, int oh, int om, int ch, int cm) =>
        new() { TenantId = t.Id, DayOfWeek = day, OpensAt = new TimeOnly(oh, om), ClosesAt = new TimeOnly(ch, cm) };

    private sealed class MenuBuilder(AppDbContext db, Tenant tenant)
    {
        public Category Category(string name, int sort)
        {
            var c = new Category { TenantId = tenant.Id, Name = name, SortOrder = sort };
            db.Categories.Add(c);
            return c;
        }

        public Product Product(Category c, string name, decimal price, int sort, string? description = null)
        {
            var p = new Product
            {
                TenantId = tenant.Id, CategoryId = c.Id, Name = name, BasePrice = price, SortOrder = sort, Description = description,
            };
            db.Products.Add(p);
            return p;
        }

        public void Group(Product p, string name, bool required, int min, int max, int sort, params (string Name, decimal Delta)[] options)
        {
            var g = new OptionGroup
            {
                TenantId = tenant.Id, ProductId = p.Id, Name = name, IsRequired = required, MinSelect = min, MaxSelect = max, SortOrder = sort,
            };
            for (var i = 0; i < options.Length; i++)
                g.Options.Add(new Option { TenantId = tenant.Id, OptionGroupId = g.Id, Name = options[i].Name, PriceDelta = options[i].Delta, SortOrder = i + 1 });
            db.OptionGroups.Add(g);
        }
    }
}
