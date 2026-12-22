using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Infrastructure.Auth;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Infrastructure.AI;
using RestaurantAgent.Infrastructure.Orders;
using RestaurantAgent.Infrastructure.Persistence;
using RestaurantAgent.Infrastructure.Tenancy;
using RestaurantAgent.Infrastructure.Time;

namespace RestaurantAgent.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        // Connection string is resolved when the context is built, so test hosts can override it.
        services.AddDbContext<AppDbContext>((sp, o) =>
            o.UseSqlServer(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));
        services.AddScoped<ITenantContext, TenantContext>();
        services.AddSingleton<IClock, SystemClock>();
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        services.AddScoped<IOrderNumberAllocator, SqlOrderNumberAllocator>();
        services.AddSingleton<IAiChatClient, OpenAiChatClient>();
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        return services;
    }
}
