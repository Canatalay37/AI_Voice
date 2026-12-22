using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace RestaurantAgent.IntegrationTests.Admin;

[Collection("db")]
public sealed class TenantAdminTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private HttpClient _admin = null!;

    public record TenantSummary(Guid Id, string Name, string Slug, bool IsActive, string? OwnerEmail, DateTimeOffset CreatedAt);

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _admin = await _f.AdminClientAsync();
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    private static object NewTenant(string slug = "kebap-evi", string ownerEmail = "owner@kebap.test", string password = "GeciciSifre1!") => new
    {
        name = "Kebap Evi", slug, phone = "+902120000003", address = "Örnek Sok. 3",
        acceptsDelivery = true, acceptsPickup = true, deliveryFee = 20m, minOrderAmount = 150m,
        ownerEmail, ownerPassword = password,
    };

    private Task<HttpResponseMessage> Create(object body) => _admin.PostJsonAsync("/api/admin/tenants", body);

    [Fact]
    public async Task Admin_creates_tenant_and_owner_can_log_in()
    {
        var res = await Create(NewTenant());
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        var tenant = await res.ReadAsync<TenantSummary>();
        Assert.Equal(("Kebap Evi", "kebap-evi", true, "owner@kebap.test"), (tenant.Name, tenant.Slug, tenant.IsActive, tenant.OwnerEmail));

        var owner = await _f.LoginAsync("owner@kebap.test", "GeciciSifre1!");
        var info = await (await owner.GetAsync("/api/restaurant/restaurant")).ReadAsync<JsonElement>();
        Assert.Equal("Kebap Evi", info.GetProperty("name").GetString());
        Assert.Equal(tenant.Id, info.GetProperty("id").GetGuid());
    }

    [Fact]
    public async Task Duplicate_slug_or_email_is_409()
    {
        Assert.Equal(HttpStatusCode.Created, (await Create(NewTenant())).StatusCode);

        var sameSlug = await Create(NewTenant(ownerEmail: "baska@kebap.test"));
        Assert.Equal(HttpStatusCode.Conflict, sameSlug.StatusCode);
        Assert.Equal("CONFLICT", await sameSlug.ProblemCodeAsync());

        var sameEmail = await Create(NewTenant(slug: "kebap-evi-2", ownerEmail: " OWNER@Kebap.TEST "));
        Assert.Equal(HttpStatusCode.Conflict, sameEmail.StatusCode);
    }

    [Theory]
    [InlineData("AB", "GeciciSifre1!")]
    [InlineData("kebap-evi", "kisa")]
    public async Task Invalid_create_request_is_400(string slug, string password)
    {
        var res = await Create(NewTenant(slug: slug, password: password));
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal("VALIDATION", await res.ProblemCodeAsync());
        Assert.Equal(0, await _f.WithDbAsync(ctx => ctx.Tenants.CountAsync()));
        Assert.False(await _f.WithDbAsync(ctx => ctx.Users.AnyAsync(u => u.Email == "owner@kebap.test")));
    }

    [Fact]
    public async Task List_shows_tenants_with_owner_email()
    {
        await Create(NewTenant());
        var list = await (await _admin.GetAsync("/api/admin/tenants")).ReadAsync<List<TenantSummary>>();
        var t = Assert.Single(list);
        Assert.Equal("owner@kebap.test", t.OwnerEmail);
    }

    [Fact]
    public async Task Deactivate_blocks_owner_login_and_reactivate_restores()
    {
        var tenant = await (await Create(NewTenant())).ReadAsync<TenantSummary>();
        var url = $"/api/admin/tenants/{tenant.Id}/status";

        var off = await _admin.PutJsonAsync(url, new { isActive = false });
        Assert.Equal(HttpStatusCode.OK, off.StatusCode);
        Assert.False((await off.ReadAsync<TenantSummary>()).IsActive);
        var login = await _f.CreateClient().PostJsonAsync("/api/auth/login", new { email = "owner@kebap.test", password = "GeciciSifre1!" });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await _admin.PutJsonAsync(url, new { isActive = true })).StatusCode);
        await _f.LoginAsync("owner@kebap.test", "GeciciSifre1!");
    }

    [Fact]
    public async Task Unknown_tenant_status_is_404() =>
        Assert.Equal(HttpStatusCode.NotFound,
            (await _admin.PutJsonAsync($"/api/admin/tenants/{Guid.NewGuid()}/status", new { isActive = false })).StatusCode);

    [Fact]
    public async Task Owner_token_is_403_on_admin_routes()
    {
        var tenant = await (await Create(NewTenant())).ReadAsync<TenantSummary>();
        var owner = _f.ClientFor(tenant.Id);
        var res = await owner.GetAsync("/api/admin/tenants");
        Assert.Equal(HttpStatusCode.Forbidden, res.StatusCode);
        Assert.Equal("FORBIDDEN", await res.ProblemCodeAsync());
    }
}
