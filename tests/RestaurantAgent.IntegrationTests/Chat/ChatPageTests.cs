using System.Net;

namespace RestaurantAgent.IntegrationTests.Chat;

[Collection("db")]
public sealed class ChatPageTests(MsSqlFixture db)
{
    [Fact]
    public async Task Chat_page_served_in_development()
    {
        await using var f = new ApiFactory(db);
        var res = await f.CreateClient().GetAsync("/chat");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("text/html", res.Content.Headers.ContentType?.MediaType);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("/api/chat/sessions", html);
        Assert.Contains("/api/dev/tenants", html);
        Assert.DoesNotContain("innerHTML = msg", html);
    }

    [Fact]
    public async Task Chat_page_absent_in_production()
    {
        await using var f = new ApiFactory(db, "Production");
        var client = f.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/chat")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/chat.html")).StatusCode);
    }
}
