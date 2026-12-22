using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Infrastructure.Auth;

namespace RestaurantAgent.UnitTests.Auth;

public class JwtTokenServiceTests
{
    private sealed class FixedClock(DateTimeOffset now) : IClock { public DateTimeOffset UtcNow => now; }

    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-22T10:00:00Z");
    private const string Key = "unit-test-signing-key-0123456789abcdef"; // 38 bytes

    private static JwtTokenService Service(string key = Key) =>
        new(Options.Create(new JwtOptions { SigningKey = key }), new FixedClock(Now));

    private static JwtSecurityToken Read(string token) => new JwtSecurityTokenHandler().ReadJwtToken(token);

    private static string Claim(JwtSecurityToken t, string type) => t.Claims.Single(c => c.Type == type).Value;

    [Fact]
    public void Owner_token_carries_sub_email_role_and_tenant()
    {
        var user = new User { Email = "owner@napoli.test", Role = UserRole.RestaurantOwner, TenantId = Guid.NewGuid() };
        var token = Read(Service().Issue(user).Token);
        Assert.Equal(user.Id.ToString(), Claim(token, AuthClaims.UserId));
        Assert.Equal("owner@napoli.test", Claim(token, AuthClaims.Email));
        Assert.Equal("RestaurantOwner", Claim(token, AuthClaims.Role));
        Assert.Equal(user.TenantId.ToString(), Claim(token, AuthClaims.TenantId));
    }

    [Fact]
    public void Admin_token_has_no_tenant_claim()
    {
        var token = Read(Service().Issue(new User { Email = "admin@x.test", Role = UserRole.Admin }).Token);
        Assert.Equal("Admin", Claim(token, AuthClaims.Role));
        Assert.DoesNotContain(token.Claims, c => c.Type == AuthClaims.TenantId);
    }

    [Fact]
    public void Token_expires_after_configured_hours()
    {
        var issued = Service().Issue(new User { Email = "a@x.test", Role = UserRole.Admin });
        Assert.Equal(DateTimeOffset.Parse("2026-12-22T18:00:00Z"), issued.ExpiresAt);
        Assert.Equal(issued.ExpiresAt.UtcDateTime, Read(issued.Token).ValidTo);
    }

    [Fact]
    public void Short_signing_key_is_rejected()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => Service(new string('k', 31)));
        Assert.Contains("Jwt:SigningKey", ex.Message);
    }
}
