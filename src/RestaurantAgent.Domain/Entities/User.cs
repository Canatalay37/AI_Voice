using RestaurantAgent.Domain.Common;
using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Domain.Entities;

/// <summary>
/// A person who can log in. Not tenant-filtered: an Admin has no restaurant, and login looks users up by e-mail
/// across all restaurants. A RestaurantOwner always has a TenantId.
/// </summary>
public class User : Entity
{
    /// <summary>Stored trimmed and lower-case.</summary>
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; }
    public Guid? TenantId { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastLoginAt { get; set; }
}
