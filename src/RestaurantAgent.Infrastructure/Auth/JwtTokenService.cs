using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Infrastructure.Auth;

public sealed class JwtTokenService : ITokenService
{
    private readonly JwtOptions _options;
    private readonly IClock _clock;
    private readonly SigningCredentials _credentials;

    public JwtTokenService(IOptions<JwtOptions> options, IClock clock)
    {
        _options = options.Value;
        _clock = clock;
        _credentials = new SigningCredentials(CreateKey(_options), SecurityAlgorithms.HmacSha256);
    }

    /// <summary>The key both for signing and for validating tokens; rejects keys shorter than 32 bytes.</summary>
    public static SymmetricSecurityKey CreateKey(JwtOptions options)
    {
        var bytes = Encoding.UTF8.GetBytes(options.SigningKey ?? "");
        if (bytes.Length < JwtOptions.MinKeyBytes)
            throw new InvalidOperationException(
                $"Jwt:SigningKey en az {JwtOptions.MinKeyBytes} bayt olmalı. dotnet user-secrets ile ayarlayın.");
        return new SymmetricSecurityKey(bytes);
    }

    public IssuedToken Issue(User user)
    {
        var now = _clock.UtcNow;
        var expires = now.AddHours(_options.LifetimeHours);
        var claims = new List<Claim>
        {
            new(AuthClaims.UserId, user.Id.ToString()),
            new(AuthClaims.Email, user.Email),
            new(AuthClaims.Role, user.Role.ToString()),
        };
        if (user.TenantId is { } tenantId) claims.Add(new Claim(AuthClaims.TenantId, tenantId.ToString()));

        var token = new JwtSecurityToken(_options.Issuer, _options.Audience, claims,
            notBefore: now.UtcDateTime, expires: expires.UtcDateTime, signingCredentials: _credentials);
        return new IssuedToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
