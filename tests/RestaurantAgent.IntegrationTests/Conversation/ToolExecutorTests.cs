using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Conversation;

[Collection("db")]
public sealed class ToolExecutorTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private async Task<JsonElement> Run(Tenant t, Guid conv, string tool, string args)
    {
        var json = await _s.InScopeAsync<IToolExecutor, string>(t, x => x.ExecuteAsync(conv, tool, args, CancellationToken.None));
        return JsonDocument.Parse(json).RootElement.Clone();
    }

    private static string? Code(JsonElement e) => e.TryGetProperty("code", out var c) ? c.GetString() : null;

    private string AddKarisik(int quantity = 1) => JsonSerializer.Serialize(new
    {
        productId = _s.Product(_s.Napoli, "Karışık").Id,
        quantity,
        optionIds = new[] { _s.OptionId(_s.Napoli, "Karışık", "Büyük") },
    });

    [Fact]
    public async Task Add_to_cart_via_tool_returns_summary_json()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var r = await Run(_s.Napoli, conv, "add_to_cart", AddKarisik());
        Assert.Equal(1, r.GetProperty("summaryVersion").GetInt32());
        Assert.Equal(340m, r.GetProperty("total").GetDecimal());
        Assert.Equal("Karışık", r.GetProperty("lines")[0].GetProperty("productName").GetString());
    }

    [Theory]
    [InlineData("{\"productId\":\"6f1c2d3e-0000-0000-0000-000000000001\",\"quantity\":\"iki\",\"optionIds\":[]}")]
    [InlineData("{\"quantity\":1}")]
    [InlineData("{\"productId\":\"not-a-guid\",\"quantity\":1,\"optionIds\":[]}")]
    [InlineData("{\"productId\":\"6f1c2d3e-0000-0000-0000-000000000001\",\"quantity\":1.5,\"optionIds\":[]}")]
    [InlineData("not json")]
    [InlineData("[1,2]")]
    public async Task Bad_arguments_return_validation_error(string args)
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var r = await Run(_s.Napoli, conv, "add_to_cart", args);
        Assert.Equal("VALIDATION", Code(r));
        Assert.False(string.IsNullOrWhiteSpace(r.GetProperty("error").GetString()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(500)]
    public async Task Quantity_out_of_range_returns_validation_error(int quantity)
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        Assert.Equal("VALIDATION", Code(await Run(_s.Napoli, conv, "add_to_cart", AddKarisik(quantity))));
    }

    [Fact]
    public async Task Unknown_tool_returns_error()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        Assert.Equal("UNKNOWN_TOOL", Code(await Run(_s.Napoli, conv, "delete_everything", "{}")));
    }

    [Fact]
    public async Task Business_error_is_returned_as_json()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var args = JsonSerializer.Serialize(new { productId = _s.Product(_s.Napoli, "Sufle").Id, quantity = 1, optionIds = Array.Empty<Guid>() });
        Assert.Equal("PRODUCT_UNAVAILABLE", Code(await Run(_s.Napoli, conv, "add_to_cart", args)));
    }

    [Fact]
    public async Task Other_tenant_product_is_not_found()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var args = JsonSerializer.Serialize(new { productId = _s.Product(_s.Burger, "Kola").Id, quantity = 1, optionIds = Array.Empty<Guid>() });
        Assert.Equal("NOT_FOUND", Code(await Run(_s.Napoli, conv, "add_to_cart", args)));
    }

    [Fact]
    public async Task Info_and_menu_tools_return_data()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var info = await Run(_s.Napoli, conv, "get_restaurant_info", "");
        Assert.Equal("Napoli Pizza", info.GetProperty("name").GetString());
        var menu = await Run(_s.Napoli, conv, "get_menu", "{\"category\":\"içecekler\"}");
        Assert.Equal(3, menu.GetProperty("categories")[0].GetProperty("products").GetArrayLength());
    }

    [Fact]
    public async Task Request_human_hands_off_conversation()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var r = await Run(_s.Napoli, conv, "request_human", "{\"reason\":\"şikayet\"}");
        Assert.Equal("handed_off", r.GetProperty("status").GetString());
        var c = await _f.WithDbAsync(ctx => ctx.Conversations.IgnoreQueryFilters().SingleAsync(x => x.Id == conv));
        Assert.Equal(ConversationStatus.HandedOff, c.Status);
        Assert.Equal("CONVERSATION_HANDED_OFF", Code(await Run(_s.Napoli, conv, "add_to_cart", AddKarisik())));
    }

    [Fact]
    public async Task Full_flow_add_details_summary_confirm()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        await Run(_s.Napoli, conv, "add_to_cart", AddKarisik());
        var details = await Run(_s.Napoli, conv, "set_order_details",
            "{\"orderType\":\"Delivery\",\"customerName\":\"Ayşe\",\"customerPhone\":\"0532 123 45 67\",\"deliveryAddress\":\"Moda Cad. 5\"}");
        Assert.Equal(0, details.GetProperty("missingDetails").GetArrayLength());

        var summary = await Run(_s.Napoli, conv, "get_cart_summary", "{}");
        var version = summary.GetProperty("summaryVersion").GetInt32();
        var confirm = await Run(_s.Napoli, conv, "confirm_order", $"{{\"summaryVersion\":{version}}}");
        Assert.Equal(1, confirm.GetProperty("orderNumber").GetInt32());
        Assert.Equal(370m, confirm.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task Update_and_remove_cart_item_tools()
    {
        var conv = await _s.NewConversationAsync(_s.Napoli);
        var added = await Run(_s.Napoli, conv, "add_to_cart", AddKarisik());
        var itemId = added.GetProperty("lines")[0].GetProperty("cartItemId").GetGuid();

        var updated = await Run(_s.Napoli, conv, "update_cart_item", $"{{\"cartItemId\":\"{itemId}\",\"quantity\":3}}");
        Assert.Equal(1020m, updated.GetProperty("subtotal").GetDecimal());

        var removed = await Run(_s.Napoli, conv, "remove_from_cart", $"{{\"cartItemId\":\"{itemId}\"}}");
        Assert.Equal(0, removed.GetProperty("lines").GetArrayLength());
    }
}
