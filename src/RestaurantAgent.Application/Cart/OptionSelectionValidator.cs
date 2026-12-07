using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Domain.Entities;

namespace RestaurantAgent.Application.Cart;

public static class OptionSelectionValidator
{
    /// <summary>Product must be active and available; options must belong to it, be active/available, unique,
    /// and each active group's count must satisfy its rules.</summary>
    /// <exception cref="AppException">PRODUCT_UNAVAILABLE or OPTION_RULES (Turkish message naming the group).</exception>
    public static void Validate(Product product, IReadOnlyCollection<Guid> optionIds)
    {
        if (!product.IsActive || !product.IsAvailable)
            throw new AppException(ErrorCodes.ProductUnavailable, $"{product.Name} şu anda satışta değil.");

        if (optionIds.Distinct().Count() != optionIds.Count)
            throw Rules("Aynı seçenek birden fazla kez seçilmiş.");

        var activeGroups = product.OptionGroups.Where(g => g.IsActive).ToList();
        var byId = activeGroups.SelectMany(g => g.Options.Select(o => (Group: g, Option: o))).ToDictionary(x => x.Option.Id);

        foreach (var id in optionIds)
        {
            if (!byId.TryGetValue(id, out var x) || !x.Option.IsActive)
                throw Rules($"Seçilen seçenek {product.Name} ürününe ait değil veya artık mevcut değil.");
            if (!x.Option.IsAvailable)
                throw Rules($"{x.Group.Name} grubundaki {x.Option.Name} seçeneği şu anda mevcut değil.");
        }

        foreach (var group in activeGroups.OrderBy(g => g.SortOrder))
        {
            var count = optionIds.Count(id => byId[id].Group.Id == group.Id);
            if (count == 0 && !group.IsRequired) continue;
            var min = group.IsRequired ? Math.Max(1, group.MinSelect) : group.MinSelect;
            if (count < min || count > group.MaxSelect)
                throw Rules(min == group.MaxSelect
                    ? $"{group.Name} için {min} seçim yapılmalı."
                    : $"{group.Name} için en az {min}, en çok {group.MaxSelect} seçim yapılmalı.");
        }
    }

    private static AppException Rules(string message) => new(ErrorCodes.OptionRules, message);
}
