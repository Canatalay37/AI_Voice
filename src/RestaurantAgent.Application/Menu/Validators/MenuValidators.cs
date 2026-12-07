using FluentValidation;

namespace RestaurantAgent.Application.Menu.Validators;

public sealed class CategoryRequestValidator : AbstractValidator<CategoryRequest>
{
    public CategoryRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
    }
}

public sealed class ProductRequestValidator : AbstractValidator<ProductRequest>
{
    public ProductRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.Description).MaximumLength(500).WithName("Açıklama");
        RuleFor(x => x.BasePrice).GreaterThanOrEqualTo(0).WithName("Taban fiyat");
        RuleFor(x => x.CategoryId).NotEmpty().WithName("Kategori");
    }
}

public sealed class OptionGroupRequestValidator : AbstractValidator<OptionGroupRequest>
{
    public OptionGroupRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.MinSelect).GreaterThanOrEqualTo(0).WithName("En az seçim");
        RuleFor(x => x.MaxSelect).GreaterThanOrEqualTo(1).WithName("En çok seçim");
        RuleFor(x => x).Must(x => x.MinSelect <= x.MaxSelect)
            .WithMessage("En az seçim, en çok seçimden büyük olamaz.");
        RuleFor(x => x).Must(x => !x.IsRequired || x.MinSelect >= 1)
            .WithMessage("Zorunlu grupta en az seçim 1 veya daha fazla olmalı.");
    }
}

public sealed class OptionRequestValidator : AbstractValidator<OptionRequest>
{
    public OptionRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.PriceDelta).GreaterThanOrEqualTo(0).WithName("Fiyat farkı");
    }
}

public sealed class RestaurantUpdateRequestValidator : AbstractValidator<RestaurantUpdateRequest>
{
    public RestaurantUpdateRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.Phone).MaximumLength(20);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.DeliveryFee).GreaterThanOrEqualTo(0).WithName("Teslimat ücreti");
        RuleFor(x => x.MinOrderAmount).GreaterThanOrEqualTo(0).WithName("Minimum tutar");
        RuleFor(x => x.TimeZone).Must(BeKnownTimeZone).WithMessage("Bilinmeyen saat dilimi.");
        RuleFor(x => x).Must(x => x.AcceptsDelivery || x.AcceptsPickup)
            .WithMessage("Restoran en az bir sipariş türü kabul etmeli.");
        RuleFor(x => x.OpeningHours).NotNull();
        RuleForEach(x => x.OpeningHours).Must(h => h.OpensAt != h.ClosesAt)
            .WithMessage("Açılış ve kapanış saati aynı olamaz.");
    }

    private static bool BeKnownTimeZone(string id) => TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);
}
