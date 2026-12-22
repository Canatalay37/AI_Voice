using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Abstractions;

public interface IAppDbContext
{
    DbSet<Tenant> Tenants { get; }
    DbSet<OpeningHour> OpeningHours { get; }
    DbSet<Category> Categories { get; }
    DbSet<Product> Products { get; }
    DbSet<OptionGroup> OptionGroups { get; }
    DbSet<Option> Options { get; }
    DbSet<Customer> Customers { get; }
    DbSet<Domain.Entities.Conversation> Conversations { get; }
    DbSet<ConversationMessage> ConversationMessages { get; }
    DbSet<Domain.Entities.Cart> Carts { get; }
    DbSet<CartItem> CartItems { get; }
    DbSet<CartItemOption> CartItemOptions { get; }
    DbSet<Order> Orders { get; }
    DbSet<OrderItem> OrderItems { get; }
    DbSet<OrderItemOption> OrderItemOptions { get; }
    DbSet<User> Users { get; }
    DatabaseFacade Database { get; }
    ChangeTracker ChangeTracker { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}
