using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Infrastructure.Auth;

namespace RestaurantAgent.IntegrationTests.Auth;

[Collection("db")]
public sealed class AuthTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private HttpClient _anon = null!;

    public Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _anon = _f.CreateClient();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private Task<HttpResponseMessage> Login(string email, string password) =>
        _anon.PostJsonAsync("/api/auth/login", new { email, password });

    private static async Task AssertInvalidCredentials(HttpResponseMessage res)
    {
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        var body = await res.ReadAsync<JsonElement>();
        Assert.Equal("INVALID_CREDENTIALS", body.GetProperty("code").GetString());
        Assert.Equal("E-posta veya şifre hatalı.", body.GetProperty("title").GetString());
    }

    [Fact]
    public async Task Admin_is_bootstrapped_and_can_log_in()
    {
        var res = await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var body = await res.ReadAsync<ApiFactory.LoginResponse>();
        Assert.Equal("Admin", body.Role);
        Assert.Null(body.TenantId);
        Assert.False(string.IsNullOrWhiteSpace(body.Token));
        Assert.Equal(_f.Clock.UtcNow.AddHours(8), body.ExpiresAt);
    }

    [Fact]
    public async Task Login_is_case_and_whitespace_insensitive_on_email() =>
        Assert.Equal(HttpStatusCode.OK, (await Login(" ADMIN@Test.Local ", ApiFactory.AdminPassword)).StatusCode);

    [Theory]
    [InlineData(ApiFactory.AdminEmail, "yanlis-sifre")]
    [InlineData("yok@test.local", ApiFactory.AdminPassword)]
    public async Task Wrong_email_or_password_gives_same_401(string email, string password) =>
        await AssertInvalidCredentials(await Login(email, password));

    [Fact]
    public async Task Inactive_user_cannot_log_in()
    {
        await _f.WithDbAsync(async ctx =>
        {
            (await ctx.Users.SingleAsync(u => u.Email == ApiFactory.AdminEmail)).IsActive = false;
            await ctx.SaveChangesAsync();
        });
        await AssertInvalidCredentials(await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
    }

    [Fact]
    public async Task Login_records_last_login_time()
    {
        await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);
        var admin = await _f.WithDbAsync(ctx => ctx.Users.SingleAsync(u => u.Email == ApiFactory.AdminEmail));
        Assert.Equal(_f.Clock.UtcNow, admin.LastLoginAt);
    }

    [Fact]
    public async Task Me_returns_current_user()
    {
        var client = await _f.AdminClientAsync();
        var me = await (await client.GetAsync("/api/auth/me")).ReadAsync<JsonElement>();
        Assert.Equal(ApiFactory.AdminEmail, me.GetProperty("email").GetString());
        Assert.Equal("Admin", me.GetProperty("role").GetString());
    }

    [Fact]
    public async Task Me_without_token_is_401()
    {
        var res = await _anon.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal("UNAUTHORIZED", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Expired_or_forged_token_is_401()
    {
        var client = await _f.AdminClientAsync();
        _f.Clock.UtcNow = _f.Clock.UtcNow.AddHours(9);
        var expired = await client.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, expired.StatusCode);
        Assert.Equal("UNAUTHORIZED", await expired.ProblemCodeAsync());

        var forger = new JwtTokenService(Options.Create(new JwtOptions { SigningKey = "some-other-signing-key-0123456789abcdef" }), _f.Clock);
        var admin = await _f.WithDbAsync(ctx => ctx.Users.SingleAsync(u => u.Role == UserRole.Admin));
        var forgedClient = _f.CreateClient();
        forgedClient.DefaultRequestHeaders.Authorization = new("Bearer", forger.Issue(admin).Token);
        var forged = await forgedClient.GetAsync("/api/auth/me");
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        Assert.Equal("UNAUTHORIZED", await forged.ProblemCodeAsync());
    }

    [Fact]
    public async Task Change_password_then_login_with_new()
    {
        var client = await _f.AdminClientAsync();
        var res = await client.PostJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFactory.AdminPassword, newPassword = "YeniSifre456!" });
        Assert.Equal(HttpStatusCode.NoContent, res.StatusCode);
        await AssertInvalidCredentials(await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword));
        Assert.Equal(HttpStatusCode.OK, (await Login(ApiFactory.AdminEmail, "YeniSifre456!")).StatusCode);
    }

    [Fact]
    public async Task Change_password_with_wrong_current_is_400_not_401()
    {
        // 401 would read as "session expired" to a client and log the user out over a typo.
        var client = await _f.AdminClientAsync();
        var res = await client.PostJsonAsync("/api/auth/change-password",
            new { currentPassword = "yanlis", newPassword = "YeniSifre456!" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("INVALID_CURRENT_PASSWORD", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task New_password_shorter_than_8_is_400()
    {
        var client = await _f.AdminClientAsync();
        var res = await client.PostJsonAsync("/api/auth/change-password",
            new { currentPassword = ApiFactory.AdminPassword, newPassword = "kisa" });
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
    }

    [Fact]
    public async Task Password_hash_is_never_plaintext()
    {
        var admin = await _f.WithDbAsync(ctx => ctx.Users.SingleAsync(u => u.Email == ApiFactory.AdminEmail));
        Assert.DoesNotContain(ApiFactory.AdminPassword, admin.PasswordHash);
    }

    [Fact]
    public async Task Login_is_rate_limited()
    {
        await using var limited = new ApiFactory(db, settings: new Dictionary<string, string> { ["Auth:LoginPermitPerMinute"] = "3" });
        var client = limited.CreateClient();
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Unauthorized,
                (await client.PostJsonAsync("/api/auth/login", new { email = "x@test.local", password = "yanlis-sifre" })).StatusCode);

        var blocked = await client.PostJsonAsync("/api/auth/login", new { email = "x@test.local", password = "yanlis-sifre" });
        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.Equal("TOO_MANY_REQUESTS", await blocked.ProblemCodeAsync());
    }

    private sealed class CountingPasswordService : IPasswordService
    {
        private readonly PasswordService _inner = new();
        public int VerifyCalls;
        public string Hash(string password) => _inner.Hash(password);
        public bool Verify(string hash, string password) { Interlocked.Increment(ref VerifyCalls); return _inner.Verify(hash, password); }
    }

    [Theory]
    [InlineData("unknown-email")]
    [InlineData("inactive-user")]
    [InlineData("wrong-password")]
    public async Task Every_failed_login_runs_exactly_one_password_check(string scenario)
    {
        // Equal work on every path, so response time does not reveal which e-mails are registered.
        var spy = new CountingPasswordService();
        await using var f = new ApiFactory(db, services: s =>
        {
            s.RemoveAll<IPasswordService>();
            s.AddSingleton<IPasswordService>(spy);
        });
        if (scenario == "inactive-user")
            await f.WithDbAsync(async ctx =>
            {
                (await ctx.Users.SingleAsync(u => u.Email == ApiFactory.AdminEmail)).IsActive = false;
                await ctx.SaveChangesAsync();
            });
        var email = scenario == "unknown-email" ? "yok@test.local" : ApiFactory.AdminEmail;
        var password = scenario == "wrong-password" ? "yanlis-sifre" : ApiFactory.AdminPassword;

        spy.VerifyCalls = 0;
        var res = await f.CreateClient().PostJsonAsync("/api/auth/login", new { email, password });

        await AssertInvalidCredentials(res);
        Assert.Equal(1, spy.VerifyCalls);
    }
}
