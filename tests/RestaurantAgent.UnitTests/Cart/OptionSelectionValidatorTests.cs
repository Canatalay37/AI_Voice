using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Application.Cart;

namespace RestaurantAgent.UnitTests.Cart;

public class OptionSelectionValidatorTests
{
    private readonly TestMenu _m = new();

    private AppException Fails(RestaurantAgent.Domain.Entities.Product p, params Guid[] ids) =>
        Assert.Throws<AppException>(() => OptionSelectionValidator.Validate(p, ids));

    [Fact]
    public void Valid_selection_passes() =>
        OptionSelectionValidator.Validate(_m.Karisik, [_m.Buyuk.Id, _m.EkstraPeynir.Id, _m.Mantar.Id]);

    [Fact]
    public void Required_group_missing_throws()
    {
        var ex = Fails(_m.Karisik, _m.EkstraPeynir.Id);
        Assert.Equal(ErrorCodes.OptionRules, ex.Code);
        Assert.Contains("Boy", ex.Message);
    }

    [Fact]
    public void Too_many_in_group_throws() =>
        Assert.Equal(ErrorCodes.OptionRules, Fails(_m.Karisik, _m.Kucuk.Id, _m.Buyuk.Id).Code);

    [Fact]
    public void Option_of_other_product_throws() =>
        Assert.Equal(ErrorCodes.OptionRules, Fails(_m.Karisik, _m.Buyuk.Id, _m.Bacon.Id).Code);

    [Fact]
    public void Duplicate_option_id_throws() =>
        Assert.Equal(ErrorCodes.OptionRules, Fails(_m.Karisik, _m.Buyuk.Id, _m.Buyuk.Id).Code);

    [Fact]
    public void Inactive_option_throws()
    {
        _m.Buyuk.IsActive = false;
        Assert.Equal(ErrorCodes.OptionRules, Fails(_m.Karisik, _m.Buyuk.Id).Code);
    }

    [Fact]
    public void Unavailable_option_throws()
    {
        _m.Mantar.IsAvailable = false;
        Assert.Equal(ErrorCodes.OptionRules, Fails(_m.Karisik, _m.Buyuk.Id, _m.Mantar.Id).Code);
    }

    [Fact]
    public void Unavailable_product_throws() =>
        Assert.Equal(ErrorCodes.ProductUnavailable, Fails(_m.Sufle).Code);

    [Fact]
    public void Inactive_product_throws()
    {
        _m.Karisik.IsActive = false;
        Assert.Equal(ErrorCodes.ProductUnavailable, Fails(_m.Karisik, _m.Buyuk.Id).Code);
    }
}
