using System.Text.Json;
using RestaurantAgent.Application.Conversation;

namespace RestaurantAgent.UnitTests.Conversation;

public class ToolDefinitionsTests
{
    [Fact]
    public void All_nine_tools_defined_with_valid_json_schema()
    {
        Assert.Equal(
            ["get_restaurant_info", "get_menu", "add_to_cart", "update_cart_item", "remove_from_cart",
             "set_order_details", "get_cart_summary", "confirm_order", "request_human"],
            ToolDefinitions.All.Select(t => t.Name));

        foreach (var tool in ToolDefinitions.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(tool.Description));
            using var doc = JsonDocument.Parse(tool.ParametersJsonSchema);
            Assert.Equal("object", doc.RootElement.GetProperty("type").GetString());
            Assert.False(doc.RootElement.GetProperty("additionalProperties").GetBoolean());
            var props = doc.RootElement.GetProperty("properties");
            if (doc.RootElement.TryGetProperty("required", out var required))
                Assert.All(required.EnumerateArray(), r => Assert.True(props.TryGetProperty(r.GetString()!, out _)));
        }
    }

    [Fact]
    public void No_tool_accepts_price_total_or_tenant()
    {
        foreach (var tool in ToolDefinitions.All)
        {
            using var doc = JsonDocument.Parse(tool.ParametersJsonSchema);
            foreach (var name in PropertyNames(doc.RootElement))
                Assert.DoesNotMatch("(?i)price|total|tenant|fee", name);
        }
    }

    [Fact]
    public void Order_type_is_enum_and_confirm_mentions_summary()
    {
        var details = ToolDefinitions.All.Single(t => t.Name == "set_order_details");
        Assert.Contains("\"Delivery\"", details.ParametersJsonSchema);
        Assert.Contains("\"Pickup\"", details.ParametersJsonSchema);
        Assert.Contains("get_cart_summary", ToolDefinitions.All.Single(t => t.Name == "confirm_order").Description);
    }

    private static IEnumerable<string> PropertyNames(JsonElement e)
    {
        if (e.ValueKind != JsonValueKind.Object) yield break;
        if (e.TryGetProperty("properties", out var props))
            foreach (var p in props.EnumerateObject())
            {
                yield return p.Name;
                foreach (var n in PropertyNames(p.Value)) yield return n;
            }
        if (e.TryGetProperty("items", out var items))
            foreach (var n in PropertyNames(items)) yield return n;
    }
}
