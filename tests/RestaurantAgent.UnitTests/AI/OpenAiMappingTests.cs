using OpenAI.Chat;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Infrastructure.AI;

namespace RestaurantAgent.UnitTests.AI;

public class OpenAiMappingTests
{
    [Fact]
    public void Maps_roles_and_tool_calls()
    {
        var call = new AiToolCall("call_1", "get_menu", "{\"category\":\"İçecekler\"}");
        var mapped = OpenAiMapping.ToChatMessages(
        [
            new AiMessage(MessageRole.System, "sistem"),
            new AiMessage(MessageRole.User, "menü?"),
            new AiMessage(MessageRole.Assistant, null, [call]),
            new AiMessage(MessageRole.Tool, "{\"categories\":[]}", ToolCallId: "call_1"),
            new AiMessage(MessageRole.Assistant, "İşte menü"),
        ]);

        Assert.IsType<SystemChatMessage>(mapped[0]);
        Assert.Equal("menü?", Assert.IsType<UserChatMessage>(mapped[1]).Content[0].Text);
        var toolCall = Assert.Single(Assert.IsType<AssistantChatMessage>(mapped[2]).ToolCalls);
        Assert.Equal(("call_1", "get_menu", call.ArgumentsJson),
            (toolCall.Id, toolCall.FunctionName, toolCall.FunctionArguments.ToString()));
        Assert.Equal("call_1", Assert.IsType<ToolChatMessage>(mapped[3]).ToolCallId);
        Assert.Equal("İşte menü", Assert.IsType<AssistantChatMessage>(mapped[4]).Content[0].Text);
    }

    [Fact]
    public void Maps_tool_definitions()
    {
        var tools = OpenAiMapping.ToChatTools(ToolDefinitions.All);
        Assert.Equal(9, tools.Count);
        Assert.Equal(ToolDefinitions.All.Select(t => t.Name), tools.Select(t => t.FunctionName));
        Assert.All(tools, t => Assert.Equal(ChatToolKind.Function, t.Kind));
    }

    [Fact]
    public async Task Missing_api_key_is_ai_not_configured()
    {
        var client = new OpenAiChatClient(Microsoft.Extensions.Options.Options.Create(new OpenAiOptions { ApiKey = "", Model = "gpt-4.1-mini" }),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<OpenAiChatClient>.Instance);
        var ex = await Assert.ThrowsAsync<RestaurantAgent.Application.Abstractions.AppException>(() =>
            client.CompleteAsync([new AiMessage(MessageRole.User, "x")], ToolDefinitions.All, CancellationToken.None));
        Assert.Equal(("AI_NOT_CONFIGURED", 503), (ex.Code, ex.StatusCode));
    }
}
