using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Domain.Entities;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Auth;

public sealed class AuthService(IAppDbContext db, IPasswordService passwords, ITokenService tokens, IClock clock)
{
    public const int MinPasswordLength = 8;

    public static string NormalizeEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

    /// <summary>
    /// Every failure gives the same answer and does the same work: one password check always runs (against a dummy
    /// hash when the e-mail is unknown), so neither the message nor the response time reveals which e-mails exist.
    /// </summary>
    public async Task<LoginResult> LoginAsync(string email, string password, CancellationToken ct)
    {
        var normalized = NormalizeEmail(email);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalized, ct);

        var passwordOk = passwords.Verify(user?.PasswordHash ?? DummyHash(), password ?? "");
        if (!passwordOk || user is null || !user.IsActive || !await TenantIsActiveAsync(user, ct))
            throw InvalidCredentials();

        user.LastLoginAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        var issued = tokens.Issue(user);
        return new LoginResult(issued.Token, issued.ExpiresAt, user.Role, user.TenantId);
    }

    public async Task<MeDto> GetMeAsync(Guid userId, CancellationToken ct)
    {
        var user = await FindAsync(userId, ct);
        var tenantName = user.TenantId is { } tid
            ? await db.Tenants.Where(t => t.Id == tid).Select(t => t.Name).FirstOrDefaultAsync(ct)
            : null;
        return new MeDto(user.Id, user.Email, user.Role, user.TenantId, tenantName);
    }

    public async Task ChangePasswordAsync(Guid userId, string currentPassword, string newPassword, CancellationToken ct)
    {
        var user = await FindAsync(userId, ct);
        // 400, not 401: a client treats 401 as "session expired" and would log the user out over a typo.
        if (!passwords.Verify(user.PasswordHash, currentPassword ?? ""))
            throw new AppException(ErrorCodes.InvalidCurrentPassword, "Mevcut şifre hatalı.");
        EnsureStrongEnough(newPassword);
        user.PasswordHash = passwords.Hash(newPassword);
        await db.SaveChangesAsync(ct);
    }

    private static string? _dummyHash;

    /// <summary>A real hash of a throwaway password, so checking it costs the same as checking a real one.</summary>
    private string DummyHash() => _dummyHash ??= passwords.Hash(Guid.NewGuid().ToString());

    public static void EnsureStrongEnough(string? password)
    {
        if ((password ?? "").Length < MinPasswordLength)
            throw new AppException(ErrorCodes.Validation, $"Şifre en az {MinPasswordLength} karakter olmalı.");
    }

    private async Task<bool> TenantIsActiveAsync(User user, CancellationToken ct) =>
        user.Role != UserRole.RestaurantOwner
        || await db.Tenants.AnyAsync(t => t.Id == user.TenantId && t.IsActive, ct);

    private async Task<User> FindAsync(Guid userId, CancellationToken ct) =>
        await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
        ?? throw new AppException(ErrorCodes.Unauthorized, "Oturum geçersiz, lütfen tekrar giriş yapın.", 401);

    private static AppException InvalidCredentials() =>
        new(ErrorCodes.InvalidCredentials, "E-posta veya şifre hatalı.", 401);
}
