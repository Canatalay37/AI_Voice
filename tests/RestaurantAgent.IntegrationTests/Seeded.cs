using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Infrastructure.Persistence;

namespace RestaurantAgent.IntegrationTests;

/// <summary>An ApiFactory DB loaded with the dev seed (Napoli Pizza, Burger Durağı) plus lookup helpers.</summary>
public sealed class Seeded
{
    public required ApiFactory Factory { get; init; }
    public required Tenant Napoli { get; init; }
    public required Tenant Burger { get; init; }
    private List<Product> _products = [];

    public static async Task<Seeded> CreateAsync(ApiFactory factory)
    {
        return await factory.WithDbAsync(async ctx =>
        {
            await DevSeeder.SeedAsync(ctx, new RestaurantAgent.Infrastructure.Auth.PasswordService(), "Owner123!", CancellationToken.None);
            var tenants = await ctx.Tenants.ToListAsync();
            return new Seeded
            {
                Factory = factory,
                Napoli = tenants.Single(t => t.Slug == "napoli-pizza"),
                Burger = tenants.Single(t => t.Slug == "burger-duragi"),
                _products = await ctx.Products.IgnoreQueryFilters().AsNoTracking()
                    .Include(p => p.OptionGroups).ThenInclude(g => g.Options).ToListAsync(),
            };
        });
    }

    public Product Product(Tenant tenant, string name) => _products.Single(p => p.TenantId == tenant.Id && p.Name == name);

    public Guid OptionId(Tenant tenant, string product, string option) =>
        Product(tenant, product).OptionGroups.SelectMany(g => g.Options).Single(o => o.Name == option).Id;

    public Task<Guid> NewConversationAsync(Tenant tenant, ConversationStatus status = ConversationStatus.Active) =>
        Factory.WithDbAsync(async ctx =>
        {
            var c = new Domain.Entities.Conversation { TenantId = tenant.Id, Channel = ConversationChannel.Text, Status = status };
            ctx.Conversations.Add(c);
            await ctx.SaveChangesAsync();
            return c.Id;
        });

    /// <summary>A DI scope with the tenant context already set, as a request would have.</summary>
    public AsyncServiceScope Scope(Tenant tenant)
    {
        var scope = Factory.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<ITenantContext>().Set(tenant.Id);
        return scope;
    }

    public async Task<T> InScopeAsync<TService, T>(Tenant tenant, Func<TService, Task<T>> action) where TService : notnull
    {
        await using var scope = Scope(tenant);
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    /// <summary>
    /// A conversation whose cart is ready to confirm, with the summary already read.
    /// Napoli: 1× Karışık (Büyük) = 340, delivery. Burger: 1× Klasik (Orta) = 210, pickup.
    /// </summary>
    public async Task<(Guid ConversationId, CartSummary Summary)> ReadyCartAsync(
        Tenant tenant, string phone = "05321234567", string name = "Ayşe Yılmaz")
    {
        var conv = await NewConversationAsync(tenant);
        await using var scope = Scope(tenant);
        var cart = scope.ServiceProvider.GetRequiredService<CartService>();
        var ct = CancellationToken.None;
        if (tenant.Id == Napoli.Id)
        {
            await cart.AddItemAsync(conv, Product(tenant, "Karışık").Id, 1, [OptionId(tenant, "Karışık", "Büyük")], null, ct);
            await cart.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Delivery, name, phone, "Moda Cad. No:5 Kadıköy", null), ct);
        }
        else
        {
            await cart.AddItemAsync(conv, Product(tenant, "Klasik").Id, 1, [OptionId(tenant, "Klasik", "Orta")], null, ct);
            await cart.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Pickup, name, phone, null, null), ct);
        }
        return (conv, await cart.GetSummaryAsync(conv, ct));
    }
}
