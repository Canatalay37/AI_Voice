using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Infrastructure.Persistence;

namespace RestaurantAgent.Infrastructure.Orders;

public sealed class SqlOrderNumberAllocator(AppDbContext db) : IOrderNumberAllocator
{
    public async Task<int> NextAsync(Guid tenantId, CancellationToken ct)
    {
        var values = await db.Database
            .SqlQuery<int>($"UPDATE Tenants SET LastOrderNumber = LastOrderNumber + 1 OUTPUT inserted.LastOrderNumber AS Value WHERE Id = {tenantId}")
            .ToListAsync(ct);
        return values.Single();
    }
}
