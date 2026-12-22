using RestaurantAgent.Domain.Enums;

namespace RestaurantAgent.Application.Auth;

public record LoginRequest(string Email, string Password);
public record LoginResult(string Token, DateTimeOffset ExpiresAt, UserRole Role, Guid? TenantId);
public record MeDto(Guid Id, string Email, UserRole Role, Guid? TenantId, string? TenantName);
public record ChangePasswordRequest(string CurrentPassword, string NewPassword);
