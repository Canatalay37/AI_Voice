using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Restaurant;

public sealed class RestaurantInfoService(
    IAppDbContext db,
    ITenantContext tenant,
    IClock clock,
    IValidator<RestaurantUpdateRequest> updateValidator)
{
    public async Task<RestaurantAdminDto> GetAdminAsync(CancellationToken ct)
    {
        var t = await LoadTenantAsync(ct);
        return ToAdminDto(t);
    }

    public async Task<RestaurantAdminDto> UpdateAdminAsync(RestaurantUpdateRequest request, CancellationToken ct)
    {
        await updateValidator.ValidateOrThrowAsync(request, ct);
        var t = await LoadTenantAsync(ct);

        t.Name = request.Name.Trim();
        t.Phone = request.Phone;
        t.Address = request.Address;
        t.TimeZone = request.TimeZone;
        t.AcceptsDelivery = request.AcceptsDelivery;
        t.AcceptsPickup = request.AcceptsPickup;
        t.DeliveryFee = request.DeliveryFee;
        t.MinOrderAmount = request.MinOrderAmount;
        t.UpdatedAt = clock.UtcNow;

        db.OpeningHours.RemoveRange(t.OpeningHours);
        t.OpeningHours = request.OpeningHours
            .Select(h => new OpeningHour { TenantId = t.Id, DayOfWeek = h.Day, OpensAt = h.OpensAt, ClosesAt = h.ClosesAt })
            .ToList();
        db.OpeningHours.AddRange(t.OpeningHours);

        await db.SaveChangesAsync(ct);
        return ToAdminDto(t);
    }

    private async Task<Tenant> LoadTenantAsync(CancellationToken ct)
    {
        var id = tenant.RequireTenantId();
        return await db.Tenants.Include(t => t.OpeningHours).FirstOrDefaultAsync(t => t.Id == id, ct)
               ?? throw new AppException(ErrorCodes.NotFound, "Restoran bulunamadı.", 404);
    }

    private static RestaurantAdminDto ToAdminDto(Tenant t) => new(
        t.Id, t.Name, t.Slug, t.Phone, t.Address, t.Currency, t.TimeZone, t.AcceptsDelivery, t.AcceptsPickup,
        t.DeliveryFee, t.MinOrderAmount,
        t.OpeningHours.OrderBy(h => h.DayOfWeek).ThenBy(h => h.OpensAt)
            .Select(h => new OpeningHourDto(h.DayOfWeek, h.OpensAt, h.ClosesAt)).ToList());
}
