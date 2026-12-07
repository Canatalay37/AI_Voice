using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Application.Restaurant;

namespace RestaurantAgent.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<MenuAdminService>();
        services.AddScoped<RestaurantInfoService>();
        return services;
    }
}
