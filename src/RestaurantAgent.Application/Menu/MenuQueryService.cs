using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.Application.Menu;

public record MenuProductDto(Guid Id, string Name, string? Description, decimal BasePrice, bool IsAvailable, IReadOnlyList<OptionGroupDto> OptionGroups);
public record MenuCategoryDto(string Name, IReadOnlyList<MenuProductDto> Products);
public record MenuDto(IReadOnlyList<MenuCategoryDto> Categories);

/// <summary>The customer-facing menu: active categories → active products → active option groups/options.</summary>
public sealed class MenuQueryService(IAppDbContext db)
{
    private static readonly CompareInfo Turkish = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;

    public async Task<MenuDto> GetMenuAsync(string? category, CancellationToken ct)
    {
        var categories = await db.Categories.Where(c => c.IsActive).OrderBy(c => c.SortOrder).ThenBy(c => c.Name).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(category))
            categories = categories.Where(c => Turkish.Compare(c.Name, category.Trim(),
                CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) == 0).ToList();

        var ids = categories.Select(c => c.Id).ToList();
        var products = await db.Products.Include(p => p.OptionGroups).ThenInclude(g => g.Options)
            .Where(p => p.IsActive && ids.Contains(p.CategoryId))
            .ToListAsync(ct);

        return new MenuDto(categories
            .Select(c => new MenuCategoryDto(c.Name, products.Where(p => p.CategoryId == c.Id)
                .OrderBy(p => p.SortOrder).ThenBy(p => p.Name)
                .Select(p => p.ToDto())
                .Select(p => new MenuProductDto(p.Id, p.Name, p.Description, p.BasePrice, p.IsAvailable, p.OptionGroups))
                .ToList()))
            .Where(c => c.Products.Count > 0)
            .ToList());
    }
}
