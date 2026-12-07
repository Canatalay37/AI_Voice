using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Orders;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Orders;

[Collection("db")]
public sealed class ConfirmOrderTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;
    private static readonly CancellationToken Ct = CancellationToken.None;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<ConfirmOrderResult> Confirm(Tenant t, Guid conv, int version) =>
        _s.InScopeAsync<OrderService, ConfirmOrderResult>(t, o => o.ConfirmAsync(conv, version, Ct));

    private Task<CartSummary> Cart(Tenant t, Func<CartService, Task<CartSummary>> action) => _s.InScopeAsync(t, action);

    private async Task<string> FailCode(Tenant t, Guid conv, int version) =>
        (await Assert.ThrowsAsync<AppException>(() => Confirm(t, conv, version))).Code;

    private Task UpdateProductAsync(Guid productId, Action<Product> change) => _f.WithDbAsync(async ctx =>
    {
        change(await ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == productId));
        await ctx.SaveChangesAsync();
    });

    [Fact]
    public async Task Confirm_creates_pending_order_with_copied_prices()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        var result = await Confirm(_s.Napoli, conv, summary.Version);
        Assert.False(result.AlreadyExisted);
        Assert.Equal(1, result.OrderNumber);
        Assert.Equal(370m, result.Total);

        var order = await _f.WithDbAsync(ctx => ctx.Orders.IgnoreQueryFilters()
            .Include(o => o.Items).ThenInclude(i => i.Options).SingleAsync(o => o.Id == result.OrderId));
        Assert.Equal(OrderStatus.Pending, order.Status);
        Assert.Equal(OrderType.Delivery, order.OrderType);
        Assert.Equal("+905321234567", order.CustomerPhone);
        Assert.Equal(30m, order.DeliveryFee);
        var item = Assert.Single(order.Items);
        Assert.Equal("Karışık", item.ProductName);
        Assert.Equal(340m, item.UnitPrice);
        var opt = Assert.Single(item.Options);
        Assert.Equal(("Boy", "Büyük", 80m), (opt.OptionGroupName, opt.OptionName, opt.PriceDelta));
    }

    [Fact]
    public async Task Confirm_without_summary_is_stale()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var s = await Cart(_s.Napoli, c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Karışık").Id, 1,
            [_s.OptionId(_s.Napoli, "Karışık", "Büyük")], null, Ct));
        Assert.Equal(ErrorCodes.SummaryStale, await FailCode(_s.Napoli, conv, s.Version));
    }

    [Fact]
    public async Task Confirm_after_cart_change_is_stale()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        await Cart(_s.Napoli, c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Kola").Id, 1, [], null, Ct));
        Assert.Equal(ErrorCodes.SummaryStale, await FailCode(_s.Napoli, conv, summary.Version));
    }

    [Fact]
    public async Task Confirm_with_old_version_number_is_stale()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        Assert.Equal(ErrorCodes.SummaryStale, await FailCode(_s.Napoli, conv, summary.Version - 1));
    }

    [Fact]
    public async Task Confirm_after_admin_price_change_is_changed()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        await UpdateProductAsync(_s.Product(_s.Napoli, "Karışık").Id, p => p.BasePrice = 280);
        Assert.Equal(ErrorCodes.SummaryChanged, await FailCode(_s.Napoli, conv, summary.Version));
    }

    [Fact]
    public async Task Confirm_with_unavailable_product_fails()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        await UpdateProductAsync(_s.Product(_s.Napoli, "Karışık").Id, p => p.IsAvailable = false);
        Assert.Equal(ErrorCodes.SummaryChanged, await FailCode(_s.Napoli, conv, summary.Version));

        var fresh = await Cart(_s.Napoli, c => c.GetSummaryAsync(conv, Ct));
        Assert.False(fresh.Lines[0].Available);
        Assert.Equal(ErrorCodes.ProductUnavailable, await FailCode(_s.Napoli, conv, fresh.Version));
    }

    [Fact]
    public async Task Empty_cart_fails()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var s = await Cart(_s.Napoli, c => c.GetSummaryAsync(conv, Ct));
        Assert.Equal(ErrorCodes.CartEmpty, await FailCode(_s.Napoli, conv, s.Version));
    }

    [Fact]
    public async Task Missing_phone_fails()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await Cart(_s.Napoli, c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Karışık").Id, 1,
            [_s.OptionId(_s.Napoli, "Karışık", "Büyük")], null, Ct));
        await Cart(_s.Napoli, c => c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Pickup, "Ali", null, null, null), Ct));
        var s = await Cart(_s.Napoli, c => c.GetSummaryAsync(conv, Ct));
        var ex = await Assert.ThrowsAsync<AppException>(() => Confirm(_s.Napoli, conv, s.Version));
        Assert.Equal(ErrorCodes.MissingDetails, ex.Code);
        Assert.Contains("customerPhone", ex.Message);
    }

    [Fact]
    public async Task Below_minimum_for_delivery_fails()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await Cart(_s.Napoli, c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Su").Id, 1, [], null, Ct));
        await Cart(_s.Napoli, c => c.SetOrderDetailsAsync(conv,
            new OrderDetailsInput(OrderType.Delivery, "Ali", "05321234567", "Adres 1", null), Ct));
        var s = await Cart(_s.Napoli, c => c.GetSummaryAsync(conv, Ct));
        Assert.Equal(ErrorCodes.BelowMinimum, await FailCode(_s.Napoli, conv, s.Version));
    }

    [Fact]
    public async Task Closed_restaurant_fails()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        _f.Clock.UtcNow = DateTimeOffset.Parse("2026-12-07T00:00:00Z"); // 03:00 Istanbul
        Assert.Equal(ErrorCodes.RestaurantClosed, await FailCode(_s.Napoli, conv, summary.Version));
    }

    [Fact]
    public async Task Second_confirm_returns_same_order()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        var first = await Confirm(_s.Napoli, conv, summary.Version);
        var second = await Confirm(_s.Napoli, conv, summary.Version);
        Assert.True(second.AlreadyExisted);
        Assert.Equal(first.OrderId, second.OrderId);
        Assert.Equal(1, await _f.WithDbAsync(ctx => ctx.Orders.IgnoreQueryFilters().CountAsync(o => o.ConversationId == conv)));
    }

    [Fact]
    public async Task Order_numbers_increment_per_tenant()
    {
        var numbers = new List<int>();
        foreach (var t in new[] { _s.Napoli, _s.Napoli, _s.Burger })
        {
            var (conv, summary) = await _s.ReadyCartAsync(t, phone: $"053212345{numbers.Count:00}");
            numbers.Add((await Confirm(t, conv, summary.Version)).OrderNumber);
        }
        Assert.Equal([1, 2, 1], numbers);
    }

    [Fact]
    public async Task Concurrent_confirms_in_two_conversations_get_distinct_numbers()
    {
        var one = await _s.ReadyCartAsync(_s.Napoli, phone: "05320000001");
        var two = await _s.ReadyCartAsync(_s.Napoli, phone: "05320000002");
        var results = await Task.WhenAll(
            Task.Run(() => Confirm(_s.Napoli, one.ConversationId, one.Summary.Version)),
            Task.Run(() => Confirm(_s.Napoli, two.ConversationId, two.Summary.Version)));
        Assert.Equal([1, 2], results.Select(r => r.OrderNumber).Order());
    }

    [Fact]
    public async Task Concurrent_confirms_of_same_conversation_create_one_order()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        var results = await Task.WhenAll(Enumerable.Range(0, 3)
            .Select(_ => Task.Run(() => Confirm(_s.Napoli, conv, summary.Version))));
        Assert.Single(results.Select(r => r.OrderId).Distinct());
        Assert.Equal(1, await _f.WithDbAsync(ctx => ctx.Orders.IgnoreQueryFilters().CountAsync(o => o.TenantId == _s.Napoli.Id)));
    }

    [Fact]
    public async Task Customer_is_upserted_by_phone()
    {
        var first = await _s.ReadyCartAsync(_s.Napoli, name: "Ayşe");
        await Confirm(_s.Napoli, first.ConversationId, first.Summary.Version);
        var second = await _s.ReadyCartAsync(_s.Napoli, name: "Ayşe Yılmaz");
        await Confirm(_s.Napoli, second.ConversationId, second.Summary.Version);

        var customers = await _f.WithDbAsync(ctx => ctx.Customers.IgnoreQueryFilters().Where(c => c.TenantId == _s.Napoli.Id).ToListAsync());
        var customer = Assert.Single(customers);
        Assert.Equal("Ayşe Yılmaz", customer.Name);
        Assert.Equal("Moda Cad. No:5 Kadıköy", customer.LastAddress);
    }

    [Fact]
    public async Task Conversation_completed_after_order()
    {
        var (conv, summary) = await _s.ReadyCartAsync(_s.Napoli);
        await Confirm(_s.Napoli, conv, summary.Version);
        var c = await _f.WithDbAsync(ctx => ctx.Conversations.IgnoreQueryFilters().SingleAsync(x => x.Id == conv));
        Assert.Equal(ConversationStatus.Completed, c.Status);
        Assert.NotNull(c.EndedAt);
        Assert.NotNull(c.CustomerId);
    }
}
