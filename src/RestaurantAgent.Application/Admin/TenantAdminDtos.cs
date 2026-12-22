namespace RestaurantAgent.Application.Admin;

public record TenantSummaryDto(Guid Id, string Name, string Slug, bool IsActive, string? OwnerEmail, DateTimeOffset CreatedAt);

public record CreateTenantRequest(
    string Name, string Slug, string? Phone, string? Address, bool AcceptsDelivery, bool AcceptsPickup,
    decimal DeliveryFee, decimal MinOrderAmount, string OwnerEmail, string OwnerPassword);

public record SetTenantStatusRequest(bool IsActive);
