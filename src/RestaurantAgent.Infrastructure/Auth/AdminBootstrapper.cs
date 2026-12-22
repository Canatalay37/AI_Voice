using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;
using RestaurantAgent.Infrastructure.Persistence;

namespace RestaurantAgent.Infrastructure.Auth;

/// <summary>Creates the first Admin from Auth:AdminEmail / Auth:AdminPassword when no Admin exists yet.</summary>
public static class AdminBootstrapper
{
    public static async Task EnsureAdminAsync(AppDbContext db, IPasswordService passwords, string? email, string? password,
        ILogger logger, CancellationToken ct)
    {
        if (await db.Users.AnyAsync(u => u.Role == UserRole.Admin, ct)) return;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning("Henüz Admin hesabı yok. Auth:AdminEmail ve Auth:AdminPassword ayarlanınca ilk açılışta oluşturulacak.");
            return;
        }
        AuthService.EnsureStrongEnough(password);

        db.Users.Add(new User
        {
            Email = AuthService.NormalizeEmail(email),
            PasswordHash = passwords.Hash(password),
            Role = UserRole.Admin,
        });
        await db.SaveChangesAsync(ct);
        logger.LogInformation("İlk Admin hesabı oluşturuldu: {Email}", AuthService.NormalizeEmail(email));
    }
}
