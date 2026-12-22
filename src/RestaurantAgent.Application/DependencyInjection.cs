using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using RestaurantAgent.Application.Admin;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Application.Cart;
using RestaurantAgent.Application.Conversation;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Application.Orders;
using RestaurantAgent.Application.Restaurant;

namespace RestaurantAgent.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(DependencyInjection).Assembly);
        services.AddScoped<MenuAdminService>();
        services.AddScoped<RestaurantInfoService>();
        services.AddScoped<MenuQueryService>();
        services.AddScoped<CartService>();
        services.AddScoped<OrderService>();
        services.AddScoped<IToolExecutor, ToolExecutor>();
        services.AddScoped<ConversationService>();
        services.AddScoped<AuthService>();
        services.AddScoped<TenantAdminService>();
        return services;
    }
}
