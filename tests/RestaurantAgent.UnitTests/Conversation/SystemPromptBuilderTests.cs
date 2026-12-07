using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.UnitTests.Conversation;

public class SystemPromptBuilderTests
{
    [Fact]
    public void System_prompt_contains_restaurant_name_and_rules()
    {
        var prompt = SystemPromptBuilder.Build(new Tenant { Name = "Napoli Pizza", Currency = "TRY" });
        Assert.Contains("Napoli Pizza", prompt);
        Assert.Contains("get_cart_summary", prompt);
        Assert.Contains("confirm_order", prompt);
        Assert.Contains("get_menu", prompt);
        Assert.Contains("dil", prompt); // answer in the customer's language
    }
}
