using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Menu;

internal static class MenuMapping
{
    public static CategoryDto ToDto(this Category c) => new(c.Id, c.Name, c.SortOrder, c.IsActive);

    public static OptionDto ToDto(this Option o) => new(o.Id, o.Name, o.PriceDelta, o.IsAvailable, o.SortOrder);

    public static OptionGroupDto ToDto(this OptionGroup g) => new(
        g.Id, g.Name, g.IsRequired, g.MinSelect, g.MaxSelect, g.SortOrder,
        g.Options.Where(o => o.IsActive).OrderBy(o => o.SortOrder).Select(ToDto).ToList());

    public static ProductDto ToDto(this Product p) => new(
        p.Id, p.CategoryId, p.Name, p.Description, p.BasePrice, p.IsAvailable, p.IsActive, p.SortOrder,
        p.OptionGroups.Where(g => g.IsActive).OrderBy(g => g.SortOrder).Select(ToDto).ToList());
}
