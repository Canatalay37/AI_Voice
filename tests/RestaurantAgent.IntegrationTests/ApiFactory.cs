using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Infrastructure.Persistence;

namespace RestaurantAgent.IntegrationTests;

public sealed class ApiFactory(MsSqlFixture db, string environment = "Development") : WebApplicationFactory<Program>
{
    public string ConnectionString { get; } = db.CreateDatabaseConnectionString();
    public FakeClock Clock { get; } = new();
    public FakeAiChatClient Ai { get; } = new();

    public const string TestSigningKey = "integration-test-signing-key-0123456789";
    public const string AdminEmail = "admin@test.local";
    public const string AdminPassword = "AdminPass123!";

    public record LoginResponse(string Token, DateTimeOffset ExpiresAt, string Role, Guid? TenantId);

    /// <summary>Logs in through the real endpoint and returns a client carrying the token.</summary>
    public async Task<HttpClient> LoginAsync(string email, string password)
    {
        var client = CreateClient();
        var res = await client.PostJsonAsync("/api/auth/login", new { email, password });
        res.EnsureSuccessStatusCode();
        var body = await res.ReadAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new("Bearer", body.Token);
        return client;
    }

    public Task<HttpClient> AdminClientAsync() => LoginAsync(AdminEmail, AdminPassword);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("ConnectionStrings:Default", ConnectionString);
        builder.UseSetting("Seed:Enabled", "false");
        builder.UseSetting("Jwt:SigningKey", TestSigningKey);
        builder.UseSetting("Auth:AdminEmail", AdminEmail);
        builder.UseSetting("Auth:AdminPassword", AdminPassword);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IClock>();
            services.AddSingleton<IClock>(Clock);
            services.RemoveAll<IAiChatClient>();
            services.AddSingleton<IAiChatClient>(Ai);
        });
    }

    public HttpClient ClientFor(Guid tenantId)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-Id", tenantId.ToString());
        return client;
    }

    /// <summary>Runs <paramref name="action"/> against a DbContext with no tenant set (sees all rows only via IgnoreQueryFilters).</summary>
    public async Task<T> WithDbAsync<T>(Func<AppDbContext, Task<T>> action)
    {
        using var scope = Services.CreateScope();
        var ctx = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await action(ctx);
    }

    public Task WithDbAsync(Func<AppDbContext, Task> action) =>
        WithDbAsync<bool>(async ctx => { await action(ctx); return true; });
}
