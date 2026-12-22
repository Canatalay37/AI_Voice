using FluentValidation;
using RestaurantAgent.Application.Auth;

namespace RestaurantAgent.Application.Admin;

public sealed class CreateTenantRequestValidator : AbstractValidator<CreateTenantRequest>
{
    public CreateTenantRequestValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Ad");
        RuleFor(x => x.Slug).Matches("^[a-z0-9-]{3,100}$")
            .WithMessage("Slug 3–100 karakter olmalı ve yalnızca küçük harf, rakam ve tire içermeli.");
        RuleFor(x => x.Phone).MaximumLength(20);
        RuleFor(x => x.Address).MaximumLength(500);
        RuleFor(x => x.DeliveryFee).GreaterThanOrEqualTo(0).WithName("Teslimat ücreti");
        RuleFor(x => x.MinOrderAmount).GreaterThanOrEqualTo(0).WithName("Minimum tutar");
        RuleFor(x => x).Must(x => x.AcceptsDelivery || x.AcceptsPickup)
            .WithMessage("Restoran en az bir sipariş türü kabul etmeli.");
        RuleFor(x => x.OwnerEmail).NotEmpty().EmailAddress().MaximumLength(256).WithName("Sahip e-postası");
        RuleFor(x => x.OwnerPassword).MinimumLength(AuthService.MinPasswordLength)
            .WithMessage($"Şifre en az {AuthService.MinPasswordLength} karakter olmalı.");
    }
}
