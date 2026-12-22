using FluentValidation;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Admin;

/// <summary>Platform-level restaurant management for the Admin. Never sets a tenant context.</summary>
public sealed class TenantAdminService(
    IAppDbContext db, IPasswordService passwords, IClock clock, IValidator<CreateTenantRequest> validator)
{
    public async Task<IReadOnlyList<TenantSummaryDto>> ListAsync(CancellationToken ct) =>
        await SummariesAsync(null, ct);

    /// <summary>Creates the restaurant and its owner's account together (one SaveChanges = one transaction).</summary>
    public async Task<TenantSummaryDto> CreateAsync(CreateTenantRequest request, CancellationToken ct)
    {
        await validator.ValidateOrThrowAsync(request, ct);
        var email = AuthService.NormalizeEmail(request.OwnerEmail);
        if (await db.Tenants.AnyAsync(t => t.Slug == request.Slug, ct))
            throw Conflict($"'{request.Slug}' slug'ı zaten kullanılıyor.");
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
            throw Conflict($"{email} e-postasıyla bir hesap zaten var.");

        var now = clock.UtcNow;
        var tenant = new Tenant
        {
            Name = request.Name.Trim(), Slug = request.Slug, Phone = request.Phone, Address = request.Address,
            Currency = "TRY", TimeZone = "Europe/Istanbul", IsActive = true,
            AcceptsDelivery = request.AcceptsDelivery, AcceptsPickup = request.AcceptsPickup,
            DeliveryFee = request.DeliveryFee, MinOrderAmount = request.MinOrderAmount,
            CreatedAt = now, UpdatedAt = now,
        };
        db.Tenants.Add(tenant);
        db.Users.Add(new User
        {
            Email = email, PasswordHash = passwords.Hash(request.OwnerPassword),
            Role = UserRole.RestaurantOwner, TenantId = tenant.Id, CreatedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Unique indexes on Tenants.Slug / Users.Email catch a simultaneous duplicate.
            throw Conflict("Bu slug veya e-posta zaten kullanılıyor.");
        }
        return (await SummariesAsync(tenant.Id, ct)).Single();
    }

    public async Task<TenantSummaryDto> SetStatusAsync(Guid id, bool isActive, CancellationToken ct)
    {
        var tenant = await db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct)
                     ?? throw new AppException(ErrorCodes.NotFound, "Restoran bulunamadı.", 404);
        tenant.IsActive = isActive;
        tenant.UpdatedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        return (await SummariesAsync(id, ct)).Single();
    }

    /// <summary>Restaurants plus each one's first owner e-mail (two simple queries, joined in memory).</summary>
    private async Task<List<TenantSummaryDto>> SummariesAsync(Guid? onlyId, CancellationToken ct)
    {
        var tenants = await db.Tenants.Where(t => onlyId == null || t.Id == onlyId).OrderBy(t => t.Name).ToListAsync(ct);
        var ids = tenants.Select(t => t.Id).ToList();
        var owners = (await db.Users
                .Where(u => u.Role == UserRole.RestaurantOwner && u.TenantId != null && ids.Contains(u.TenantId.Value))
                .OrderBy(u => u.CreatedAt)
                .Select(u => new { TenantId = u.TenantId!.Value, u.Email })
                .ToListAsync(ct))
            .GroupBy(o => o.TenantId)
            .ToDictionary(g => g.Key, g => g.First().Email);
        return tenants.Select(t => new TenantSummaryDto(
            t.Id, t.Name, t.Slug, t.IsActive, owners.GetValueOrDefault(t.Id), t.CreatedAt)).ToList();
    }

    private static AppException Conflict(string message) => new(ErrorCodes.Conflict, message, 409);
}
