using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Conversation;

namespace RestaurantAgent.IntegrationTests.Chat;

[Collection("db")]
public sealed class ChatApiTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;
    private HttpClient _http = null!;

    public record SessionResponse(Guid SessionId, string Greeting);

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
        _http = _f.CreateClient();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private async Task<Guid> NewSessionAsync()
    {
        var res = await _http.PostJsonAsync("/api/chat/sessions", new { tenantId = _s.Napoli.Id });
        return (await res.ReadAsync<SessionResponse>()).SessionId;
    }

    private Task<HttpResponseMessage> Send(Guid id, string text) =>
        _http.PostJsonAsync($"/api/chat/sessions/{id}/messages", new { text });

    [Fact]
    public async Task Create_session_returns_greeting()
    {
        var res = await _http.PostJsonAsync("/api/chat/sessions", new { tenantId = _s.Napoli.Id });
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var body = await res.ReadAsync<SessionResponse>();
        Assert.NotEqual(Guid.Empty, body.SessionId);
        Assert.Equal("Merhaba, Napoli Pizza! Hoş geldiniz. Size nasıl yardımcı olabilirim?", body.Greeting);
    }

    [Fact]
    public async Task Create_session_for_unknown_tenant_returns_404()
    {
        var res = await _http.PostJsonAsync("/api/chat/sessions", new { tenantId = Guid.NewGuid() });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }

    [Fact]
    public async Task Send_message_returns_reply_and_cart()
    {
        var id = await NewSessionAsync();
        var args = JsonSerializer.Serialize(new { productId = _s.Product(_s.Napoli, "Kola").Id, quantity = 2, optionIds = Array.Empty<Guid>() });
        _f.Ai.CallTools(("add_to_cart", args)).Reply("İki kola ekledim.");

        var res = await Send(id, "2 kola");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadAsync<JsonElement>();
        Assert.Equal("İki kola ekledim.", body.GetProperty("reply").GetString());
        Assert.Equal(80m, body.GetProperty("cart").GetProperty("total").GetDecimal());
        Assert.Equal("add_to_cart", body.GetProperty("toolCalls")[0].GetProperty("name").GetString());
        Assert.Equal("Active", body.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, body.GetProperty("orderNumber").ValueKind);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_text_returns_400(string text)
    {
        var res = await Send(await NewSessionAsync(), text);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
        Assert.Empty(_f.Ai.Calls);
    }

    [Fact]
    public async Task Missing_text_returns_400()
    {
        var res = await _http.PostJsonAsync($"/api/chat/sessions/{await NewSessionAsync()}/messages", new { });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Text_over_2000_chars_returns_400()
    {
        var res = await Send(await NewSessionAsync(), new string('a', 2001));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Turkish_text_roundtrips()
    {
        const string text = "Çift peynirli, şöyle ğüşıöç İĞÜŞÖÇ";
        var id = await NewSessionAsync();
        _f.Ai.Reply("Peki: ğüşıöç");
        await Send(id, text);

        var dto = await (await _http.GetAsync($"/api/chat/sessions/{id}")).ReadAsync<ConversationDto>();
        Assert.Equal(text, dto.Messages.Single(m => m.Role == "user").Content);
        Assert.Equal("Peki: ğüşıöç", dto.Messages[^1].Content);
        Assert.Equal("Napoli Pizza", dto.TenantName);
    }

    [Fact]
    public async Task Concurrent_messages_one_gets_409_history_intact()
    {
        var id = await NewSessionAsync();
        _f.Ai.Delay = TimeSpan.FromMilliseconds(700);

        var responses = await Task.WhenAll(Send(id, "bir"), Send(id, "iki"));
        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], responses.Select(r => r.StatusCode).Order());
        Assert.Equal("CONCURRENT_MESSAGE", await responses.Single(r => r.StatusCode == HttpStatusCode.Conflict).ProblemCodeAsync());

        var sequences = await _f.WithDbAsync(ctx => ctx.ConversationMessages
            .Where(m => m.ConversationId == id).OrderBy(m => m.Sequence).Select(m => m.Sequence).ToListAsync());
        Assert.Equal(Enumerable.Range(1, sequences.Count), sequences);
        Assert.Equal(3, sequences.Count); // greeting, winning user message, its reply
    }

    [Fact]
    public async Task Unknown_session_returns_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Send(Guid.NewGuid(), "merhaba")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync($"/api/chat/sessions/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Chat_endpoints_absent_in_production()
    {
        await using var prod = new ApiFactory(db, "Production");
        var res = await prod.CreateClient().PostJsonAsync("/api/chat/sessions", new { tenantId = _s.Napoli.Id });
        Assert.Equal(HttpStatusCode.NotFound, res.StatusCode);
    }
}
