namespace RestaurantAgent.Application.Menu;

public record CategoryDto(Guid Id, string Name, int SortOrder, bool IsActive);
public record CategoryRequest(string Name, int SortOrder);

public record ProductDto(
    Guid Id, Guid CategoryId, string Name, string? Description, decimal BasePrice,
    bool IsAvailable, bool IsActive, int SortOrder, IReadOnlyList<OptionGroupDto> OptionGroups);
public record ProductRequest(Guid CategoryId, string Name, string? Description, decimal BasePrice, bool IsAvailable, int SortOrder);

public record OptionGroupDto(
    Guid Id, string Name, bool IsRequired, int MinSelect, int MaxSelect, int SortOrder, IReadOnlyList<OptionDto> Options);
public record OptionGroupRequest(string Name, bool IsRequired, int MinSelect, int MaxSelect, int SortOrder);

public record OptionDto(Guid Id, string Name, decimal PriceDelta, bool IsAvailable, int SortOrder);
public record OptionRequest(string Name, decimal PriceDelta, bool IsAvailable, int SortOrder);

public record OpeningHourDto(DayOfWeek Day, TimeOnly OpensAt, TimeOnly ClosesAt);

public record RestaurantAdminDto(
    Guid Id, string Name, string Slug, string? Phone, string? Address, string Currency, string TimeZone,
    bool AcceptsDelivery, bool AcceptsPickup, decimal DeliveryFee, decimal MinOrderAmount,
    IReadOnlyList<OpeningHourDto> OpeningHours);

public record RestaurantUpdateRequest(
    string Name, string? Phone, string? Address, string TimeZone, bool AcceptsDelivery, bool AcceptsPickup,
    decimal DeliveryFee, decimal MinOrderAmount, IReadOnlyList<OpeningHourDto> OpeningHours);
