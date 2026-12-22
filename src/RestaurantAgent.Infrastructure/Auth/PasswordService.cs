using Microsoft.AspNetCore.Identity;
using RestaurantAgent.Application.Auth;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Infrastructure.Auth;

/// <summary>ASP.NET Core Identity's hasher (salted PBKDF2), without the rest of Identity.</summary>
public sealed class PasswordService : IPasswordService
{
    private static readonly User Unused = new();
    private readonly PasswordHasher<User> _hasher = new();

    public string Hash(string password) => _hasher.HashPassword(Unused, password);

    public bool Verify(string hash, string password) =>
        _hasher.VerifyHashedPassword(Unused, hash, password) != PasswordVerificationResult.Failed;
}
