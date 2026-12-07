using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.IntegrationTests.Conversation;

[Collection("db")]
public sealed class ConversationServiceTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;
    private FakeAiChatClient Ai => _f.Ai;
    private static readonly CancellationToken Ct = CancellationToken.None;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    // Each call gets a fresh scope with no tenant set, like a chat request.
    private async Task<T> Svc<T>(Func<ConversationService, Task<T>> action)
    {
        await using var scope = _f.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<ConversationService>());
    }

    private Task<StartConversationResult> Start(Tenant t) => Svc(c => c.StartAsync(t.Id, ConversationChannel.Text, Ct));
    private Task<ChatTurnResult> Send(Guid conv, string text) => Svc(c => c.SendUserMessageAsync(conv, text, Ct));

    private string AddArgs(Tenant t, string product, params string[] options) => JsonSerializer.Serialize(new
    {
        productId = _s.Product(t, product).Id,
        quantity = 1,
        optionIds = options.Select(o => _s.OptionId(t, product, o)),
    });

    [Fact]
    public async Task Start_saves_template_greeting()
    {
        var r = await Start(_s.Napoli);
        Assert.Equal("Merhaba, Napoli Pizza! Hoş geldiniz. Size nasıl yardımcı olabilirim?", r.Greeting);
        var dto = await Svc(c => c.GetAsync(r.ConversationId, Ct));
        var msg = Assert.Single(dto.Messages);
        Assert.Equal(("assistant", r.Greeting), (msg.Role, msg.Content));
        Assert.Equal(0, dto.Cart.Version);
        Assert.Empty(Ai.Calls);
    }

    [Fact]
    public async Task Start_when_closed_says_so()
    {
        _f.Clock.UtcNow = DateTimeOffset.Parse("2026-12-07T00:00:00Z"); // 03:00 Istanbul
        var r = await Start(_s.Napoli);
        Assert.EndsWith(" Şu anda kapalıyız, ancak sorularınızı yanıtlayabilirim.", r.Greeting);
    }

    [Fact]
    public async Task Start_for_unknown_tenant_is_not_found()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() =>
            Svc(c => c.StartAsync(Guid.NewGuid(), ConversationChannel.Text, Ct)));
        Assert.Equal(ErrorCodes.NotFound, ex.Code);
    }

    [Fact]
    public async Task Plain_reply_is_saved_and_returned()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.Reply("Tabii, menümüzde pizzalar var.");
        var r = await Send(conv, "Neler var?");
        Assert.Equal("Tabii, menümüzde pizzalar var.", r.Reply);
        Assert.Empty(r.ToolCalls);
        Assert.Equal(ConversationStatus.Active, r.Status);

        var dto = await Svc(c => c.GetAsync(conv, Ct));
        Assert.Equal(["assistant", "user", "assistant"], dto.Messages.Select(m => m.Role));
        Assert.Equal("Neler var?", dto.Messages[1].Content);
    }

    [Fact]
    public async Task Tool_call_round_trip()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.CallTools(("add_to_cart", AddArgs(_s.Napoli, "Karışık", "Büyük"))).Reply("Ekledim");

        var r = await Send(conv, "Büyük karışık pizza");
        Assert.Equal("Ekledim", r.Reply);
        Assert.Single(r.Cart.Lines);
        var trace = Assert.Single(r.ToolCalls);
        Assert.Equal("add_to_cart", trace.Name);
        Assert.Contains("\"summaryVersion\":1", trace.ResultJson);

        // Second AI request carries the assistant tool call and the tool result, linked by id.
        var second = Ai.Calls[1];
        var call = Assert.Single(second[^2].ToolCalls!);
        Assert.Equal(MessageRole.Tool, second[^1].Role);
        Assert.Equal(call.Id, second[^1].ToolCallId);
    }

    [Fact]
    public async Task History_sent_to_ai_starts_with_system_prompt_and_greeting()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        await Send(conv, "Merhaba");
        var first = Ai.Calls[0];
        Assert.Equal(MessageRole.System, first[0].Role);
        Assert.Contains("Napoli Pizza", first[0].Content);
        Assert.Equal(MessageRole.Assistant, first[1].Role);
        Assert.StartsWith("Merhaba, Napoli Pizza!", first[1].Content);
        Assert.Equal((MessageRole.User, "Merhaba"), (first[2].Role, first[2].Content));
    }

    [Fact]
    public async Task History_is_reloaded_on_next_turn()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.CallTools(("get_menu", "{}")).Reply("Menü bu");
        await Send(conv, "Menü?");
        await Send(conv, "Teşekkürler");
        // system, greeting, user, assistant(tool call), tool, assistant, user
        Assert.Equal(
            [MessageRole.System, MessageRole.Assistant, MessageRole.User, MessageRole.Assistant, MessageRole.Tool, MessageRole.Assistant, MessageRole.User],
            Ai.Calls[^1].Select(m => m.Role));
    }

    [Fact]
    public async Task Stops_after_eight_rounds()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.Default = () => new AiResponse(null, [new AiToolCall($"c{Guid.NewGuid():N}", "get_restaurant_info", "{}")]);
        var r = await Send(conv, "Döngü");
        Assert.Equal(8, Ai.Calls.Count);
        Assert.Equal("Üzgünüm, bir sorun oluştu. Lütfen tekrar dener misiniz?", r.Reply);
        Assert.Equal(8, r.ToolCalls.Count);
    }

    [Fact]
    public async Task Handed_off_conversation_does_not_call_ai()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.CallTools(("request_human", "{\"reason\":\"şikayet\"}")).Reply("Sizi aktarıyorum.");
        var first = await Send(conv, "Yetkiliyle görüşmek istiyorum");
        Assert.Equal(ConversationStatus.HandedOff, first.Status);
        var callsBefore = Ai.Calls.Count;

        var r = await Send(conv, "Orada mısınız?");
        Assert.Equal("Sizi bir yetkiliye aktardık.", r.Reply);
        Assert.Equal(callsBefore, Ai.Calls.Count);
        Assert.Equal(ConversationStatus.HandedOff, r.Status);
    }

    [Fact]
    public async Task Tenant_comes_from_conversation_not_input()
    {
        var conv = (await Start(_s.Burger)).ConversationId;
        Ai.CallTools(("add_to_cart", AddArgs(_s.Napoli, "Karışık", "Büyük"))).Reply("Olmadı");
        var r = await Send(conv, "Napoli'nin pizzasını ekle");
        Assert.Contains("\"code\":\"NOT_FOUND\"", Assert.Single(r.ToolCalls).ResultJson);
        Assert.Empty(r.Cart.Lines);
    }

    [Fact]
    public async Task Order_number_returned_after_confirm()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.CallTools(
                ("add_to_cart", AddArgs(_s.Napoli, "Karışık", "Büyük")),
                ("set_order_details", "{\"orderType\":\"Delivery\",\"customerName\":\"Ayşe\",\"customerPhone\":\"05321234567\",\"deliveryAddress\":\"Moda Cad. 5\"}"))
            .CallTools(("get_cart_summary", "{}"))
            .CallTools(("confirm_order", "{\"summaryVersion\":2}"))
            .Reply("Siparişiniz alındı, numaranız 1.");

        var r = await Send(conv, "Evet onaylıyorum");
        Assert.Equal(1, r.OrderNumber);
        Assert.Equal(ConversationStatus.Completed, r.Status);
        Assert.Equal(4, r.ToolCalls.Count);
        Assert.Equal(1, (await Svc(c => c.GetAsync(conv, Ct))).OrderNumber);
    }

    [Fact]
    public async Task Ai_failure_closes_turn_so_next_message_works()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        Ai.Enqueue(() => throw new AppException("AI_DOWN", "AI yok", 503));
        var ex = await Assert.ThrowsAsync<AppException>(() => Send(conv, "Merhaba"));
        Assert.Equal("AI_DOWN", ex.Code);

        Ai.Reply("Buradayım");
        Assert.Equal("Buradayım", (await Send(conv, "Merhaba?")).Reply);
    }

    [Fact]
    public async Task Message_while_turn_in_progress_is_rejected()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        // Simulate an in-flight turn: last saved message is the user's, with no reply yet.
        await _f.WithDbAsync(async ctx =>
        {
            ctx.ConversationMessages.Add(new ConversationMessage
            {
                ConversationId = conv, Sequence = 2, Role = MessageRole.User, Content = "ilk", CreatedAt = _f.Clock.UtcNow,
            });
            await ctx.SaveChangesAsync();
        });
        var ex = await Assert.ThrowsAsync<AppException>(() => Send(conv, "ikinci"));
        Assert.Equal(ErrorCodes.ConcurrentMessage, ex.Code);
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task Unknown_conversation_is_not_found()
    {
        var ex = await Assert.ThrowsAsync<AppException>(() => Send(Guid.NewGuid(), "x"));
        Assert.Equal(404, ex.StatusCode);
    }

    [Fact]
    public async Task Interrupted_tool_call_gets_synthetic_result_in_next_request()
    {
        var conv = (await Start(_s.Napoli)).ConversationId;
        // A turn that died after the assistant's tool call was saved but before its result was:
        await _f.WithDbAsync(async ctx =>
        {
            var at = _f.Clock.UtcNow;
            ctx.ConversationMessages.AddRange(
                new ConversationMessage { ConversationId = conv, Sequence = 2, Role = MessageRole.User, Content = "menü", CreatedAt = at },
                new ConversationMessage
                {
                    ConversationId = conv, Sequence = 3, Role = MessageRole.Assistant, CreatedAt = at,
                    ToolCallsJson = "[{\"id\":\"call_lost\",\"name\":\"get_menu\",\"argumentsJson\":\"{}\"}]",
                },
                new ConversationMessage { ConversationId = conv, Sequence = 4, Role = MessageRole.Assistant, Content = "Üzgünüm", CreatedAt = at });
            await ctx.SaveChangesAsync();
        });

        await Send(conv, "Tekrar deneyelim");

        var sent = Ai.Calls[0];
        var callIndex = sent.ToList().FindIndex(m => m.ToolCalls?.Any(c => c.Id == "call_lost") == true);
        var answer = sent[callIndex + 1];
        Assert.Equal((MessageRole.Tool, "call_lost"), (answer.Role, answer.ToolCallId));
        Assert.Contains("TOOL_FAILED", answer.Content);
    }
}
