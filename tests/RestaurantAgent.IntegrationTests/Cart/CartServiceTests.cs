using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Cart;

[Collection("db")]
public sealed class CartServiceTests(MsSqlFixture db) : IAsyncLifetime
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

    private Task<CartSummary> Cart(Func<CartService, Task<CartSummary>> action) =>
        _s.InScopeAsync(_s.Napoli, action);

    private Task<CartSummary> AddKarisikBuyuk(Guid conv, int qty = 1) =>
        Cart(c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Karışık").Id, qty,
            [_s.OptionId(_s.Napoli, "Karışık", "Büyük")], null, Ct));

    [Fact]
    public async Task Add_item_returns_priced_summary_and_bumps_version()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var summary = await AddKarisikBuyuk(conv);
        Assert.Equal(1, summary.Version);
        Assert.Equal(340m, summary.Total);
        var line = Assert.Single(summary.Lines);
        Assert.Equal("Büyük", Assert.Single(line.Options).Name);
    }

    [Fact]
    public async Task Adding_other_tenant_product_returns_not_found()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Cart(c => c.AddItemAsync(conv, _s.Product(_s.Burger, "Kola").Id, 1, [], null, Ct)));
        Assert.Equal(ErrorCodes.NotFound, ex.Code);
    }

    [Fact]
    public async Task Cart_of_other_tenant_conversation_not_accessible()
    {
        var convA = await _s.NewConversationAsync(_s.Napoli);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            _s.InScopeAsync<CartService, CartSummary>(_s.Burger, c => c.PeekSummaryAsync(convA, Ct)));
        Assert.Equal(ErrorCodes.NotFound, ex.Code);
    }

    [Fact]
    public async Task Update_quantity_zero_removes_item()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var added = await AddKarisikBuyuk(conv);
        var updated = await Cart(c => c.UpdateItemAsync(conv, added.Lines[0].CartItemId, 0, null, null, Ct));
        Assert.Empty(updated.Lines);
        Assert.Equal(2, updated.Version);
    }

    [Fact]
    public async Task Update_options_and_quantity_reprices()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var added = await AddKarisikBuyuk(conv);
        var updated = await Cart(c => c.UpdateItemAsync(conv, added.Lines[0].CartItemId, 2,
            [_s.OptionId(_s.Napoli, "Karışık", "Küçük"), _s.OptionId(_s.Napoli, "Karışık", "Mantar")], "acılı", Ct));
        var line = Assert.Single(updated.Lines);
        Assert.Equal(275m, line.UnitPrice);
        Assert.Equal(550m, line.LineTotal);
        Assert.Equal("acılı", line.Note);
    }

    [Fact]
    public async Task Remove_item_removes_it()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var added = await AddKarisikBuyuk(conv);
        Assert.Empty((await Cart(c => c.RemoveItemAsync(conv, added.Lines[0].CartItemId, Ct))).Lines);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public async Task Quantity_out_of_range_rejected(int qty)
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var ex = await Assert.ThrowsAsync<AppException>(() => AddKarisikBuyuk(conv, qty));
        Assert.Equal(ErrorCodes.Validation, ex.Code);
    }

    [Fact]
    public async Task Pickup_rejected_by_delivery_only_restaurant()
    {
        // Burger Durağı is pickup-only, so Delivery is the order type it does not accept.
        var conv = await _s.NewConversationAsync(_s.Burger);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            _s.InScopeAsync<CartService, CartSummary>(_s.Burger, c =>
                c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Delivery, "Ali", null, "Adres", null), Ct)));
        Assert.Equal(ErrorCodes.OrderTypeNotAccepted, ex.Code);
    }

    [Theory]
    [InlineData("0532 123 45 67")]
    [InlineData("5321234567")]
    [InlineData("+90 532 123 45 67")]
    [InlineData("(0532) 123-45-67")]
    public async Task Phone_normalized_to_e164(string phone)
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var s = await Cart(c => c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Pickup, "Ayşe", phone, null, null), Ct));
        Assert.Equal("+905321234567", s.CustomerPhone);
    }

    [Theory]
    [InlineData("12345")]
    [InlineData("0212 123 45 67")]
    [InlineData("abc")]
    public async Task Invalid_phone_rejected(string phone)
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Cart(c => c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Pickup, "Ayşe", phone, null, null), Ct)));
        Assert.Equal(ErrorCodes.Validation, ex.Code);
    }

    [Fact]
    public async Task Order_details_null_fields_keep_previous_values()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await Cart(c => c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Delivery, "Ayşe", null, null, null), Ct));
        var s = await Cart(c => c.SetOrderDetailsAsync(conv, new OrderDetailsInput(OrderType.Delivery, null, "05321234567", "Moda Cad. 5", null), Ct));
        Assert.Equal("Ayşe", s.CustomerName);
        Assert.Empty(s.MissingDetails);
        Assert.Equal(30m, s.DeliveryFee);
    }

    [Fact]
    public async Task Get_summary_records_version_and_hash()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await AddKarisikBuyuk(conv);
        var summary = await Cart(c => c.GetSummaryAsync(conv, Ct));
        var cart = await _f.WithDbAsync(ctx => ctx.Carts.IgnoreQueryFilters().SingleAsync(c => c.ConversationId == conv));
        Assert.Equal(summary.Version, cart.LastSummaryVersion);
        Assert.Equal(CartSummaryHasher.Compute(summary), cart.LastSummaryHash);
    }

    [Fact]
    public async Task Peek_summary_records_nothing()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await AddKarisikBuyuk(conv);
        await Cart(c => c.PeekSummaryAsync(conv, Ct));
        var cart = await _f.WithDbAsync(ctx => ctx.Carts.IgnoreQueryFilters().SingleAsync(c => c.ConversationId == conv));
        Assert.Null(cart.LastSummaryVersion);
        Assert.Null(cart.LastSummaryHash);
    }

    [Fact]
    public async Task Peek_without_cart_returns_empty_summary_and_creates_nothing()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var s = await Cart(c => c.PeekSummaryAsync(conv, Ct));
        Assert.Empty(s.Lines);
        Assert.False(await _f.WithDbAsync(ctx => ctx.Carts.IgnoreQueryFilters().AnyAsync(c => c.ConversationId == conv)));
    }

    [Fact]
    public async Task Completed_conversation_cart_is_locked()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli, ConversationStatus.Completed);
        var ex = await Assert.ThrowsAsync<AppException>(() => AddKarisikBuyuk(conv));
        Assert.Equal(ErrorCodes.ConversationCompleted, ex.Code);
    }

    [Fact]
    public async Task Handed_off_conversation_cart_is_locked()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli, ConversationStatus.HandedOff);
        var ex = await Assert.ThrowsAsync<AppException>(() => AddKarisikBuyuk(conv));
        Assert.Equal(ErrorCodes.ConversationHandedOff, ex.Code);
    }

    [Fact]
    public async Task Item_note_over_200_chars_rejected()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Cart(c => c.AddItemAsync(conv, _s.Product(_s.Napoli, "Kola").Id, 1, [], new string('x', 201), Ct)));
        Assert.Equal(ErrorCodes.Validation, ex.Code);
    }
}
