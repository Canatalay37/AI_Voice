using System.Text;
using System.Threading.RateLimiting;
using Microsoft.OpenApi;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RestaurantAgent.API.Middleware;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Infrastructure.Auth;

namespace RestaurantAgent.API.Auth;

public static class AuthSetup
{
    public const string LoginRateLimitPolicy = "login";

    /// <summary>
    /// Limits login attempts per client IP (Auth:LoginPermitPerMinute, default 10) against password guessing.
    /// </summary>
    public static IServiceCollection AddLoginRateLimit(this IServiceCollection services)
    {
        services.AddRateLimiter(o =>
        {
            o.AddPolicy(LoginRateLimitPolicy, http =>
            {
                var permit = http.RequestServices.GetRequiredService<IConfiguration>()
                    .GetValue("Auth:LoginPermitPerMinute", 10);
                return RateLimitPartition.GetFixedWindowLimiter(
                    http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions { PermitLimit = permit, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
            });
            o.OnRejected = (ctx, _) => new ValueTask(ProblemWriter.WriteAsync(ctx.HttpContext,
                StatusCodes.Status429TooManyRequests, "Çok fazla deneme. Lütfen biraz sonra tekrar deneyin.",
                ErrorCodes.TooManyRequests));
        });
        return services;
    }

    /// <summary>Swagger UI gets an "Authorize" button that sends "Authorization: Bearer &lt;token&gt;".</summary>
    public static IServiceCollection AddSwaggerWithBearer(this IServiceCollection services) =>
        services.AddSwaggerGen(o =>
        {
            o.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "POST /api/auth/login ile aldığınız token'ı yapıştırın.",
            });
            o.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
            });
        });

    /// <summary>JWT Bearer validation with the same key/issuer/audience the tokens are signed with.</summary>
    public static IServiceCollection AddJwtAuth(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.Section))
            .Validate(o => Encoding.UTF8.GetByteCount(o.SigningKey ?? "") >= JwtOptions.MinKeyBytes,
                $"Jwt:SigningKey en az {JwtOptions.MinKeyBytes} bayt olmalı. dotnet user-secrets ile ayarlayın.")
            .ValidateOnStart();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>, IClock>((o, jwt, clock) =>
            {
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Issuer,
                    ValidAudience = jwt.Value.Audience,
                    IssuerSigningKey = JwtTokenService.CreateKey(jwt.Value),
                    NameClaimType = AuthClaims.UserId,
                    RoleClaimType = AuthClaims.Role,
                    // Lifetime is checked against IClock (not the machine clock) so tests can move time.
                    LifetimeValidator = (notBefore, expires, _, _) =>
                    {
                        var now = clock.UtcNow.UtcDateTime;
                        return (notBefore is null || notBefore <= now) && expires is not null && expires > now;
                    },
                };
                o.Events = new JwtBearerEvents
                {
                    OnChallenge = async ctx =>
                    {
                        ctx.HandleResponse();
                        await ProblemWriter.WriteAsync(ctx.HttpContext, StatusCodes.Status401Unauthorized,
                            "Giriş yapmanız gerekiyor veya oturumunuzun süresi doldu.", ErrorCodes.Unauthorized);
                    },
                    OnForbidden = ctx => ProblemWriter.WriteAsync(ctx.HttpContext, StatusCodes.Status403Forbidden,
                        "Bu işlem için yetkiniz yok.", ErrorCodes.Forbidden),
                };
            });
        services.AddAuthorization();
        return services;
    }
}
