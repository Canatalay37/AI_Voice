using Microsoft.EntityFrameworkCore;
using RestaurantAgent.Application.Menu;
using RestaurantAgent.Application.Restaurant;

namespace RestaurantAgent.IntegrationTests.Menu;

[Collection("db")]
public sealed class MenuQueryTests(MsSqlFixture db) : IAsyncLifetime
{
    private ApiFactory _f = null!;
    private Seeded _s = null!;
    private static readonly CancellationToken Ct = CancellationToken.None;

    public async Task InitializeAsync()
    {
        _f = new ApiFactory(db);
        _s = await Seeded.CreateAsync(_f);
    }

    public async Task DisposeAsync() => await _f.DisposeAsync();

    [Fact]
    public async Task Menu_excludes_inactive_products_and_options()
    {
        await _f.WithDbAsync(async ctx =>
        {
            var ayranId = _s.Product(_s.Napoli, "Ayran").Id;
            var zeytinId = _s.OptionId(_s.Napoli, "Margarita", "Zeytin");
            (await ctx.Products.IgnoreQueryFilters().SingleAsync(p => p.Id == ayranId)).IsActive = false;
            (await ctx.Options.IgnoreQueryFilters().SingleAsync(o => o.Id == zeytinId)).IsActive = false;
            await ctx.SaveChangesAsync();
        });

        var menu = await _s.InScopeAsync<MenuQueryService, MenuDto>(_s.Napoli, m => m.GetMenuAsync(null, Ct));
        var products = menu.Categories.SelectMany(c => c.Products).ToList();
        Assert.DoesNotContain(products, p => p.Name == "Ayran");
        Assert.DoesNotContain(products, p => p.BasePrice == 45m); // Burger's Kola
        var margarita = products.Single(p => p.Name == "Margarita");
        Assert.DoesNotContain(margarita.OptionGroups.SelectMany(g => g.Options), o => o.Name == "Zeytin");
        Assert.False(products.Single(p => p.Name == "Sufle").IsAvailable);
        Assert.Equal(["Pizzalar", "İçecekler", "Tatlılar"], menu.Categories.Select(c => c.Name));
    }

    [Theory]
    [InlineData("içecekler")]
    [InlineData("İÇECEKLER")]
    public async Task Category_filter_is_case_insensitive_turkish(string category)
    {
        var menu = await _s.InScopeAsync<MenuQueryService, MenuDto>(_s.Napoli, m => m.GetMenuAsync(category, Ct));
        Assert.Equal("İçecekler", Assert.Single(menu.Categories).Name);
    }

    [Fact]
    public async Task Restaurant_info_reports_open_and_today_hours()
    {
        // FakeClock: Monday 13:00 Istanbul
        var info = await _s.InScopeAsync<RestaurantInfoService, RestaurantInfoDto>(_s.Burger, r => r.GetInfoAsync(Ct));
        Assert.True(info.IsOpenNow);
        Assert.Equal(["12:00–00:00"], info.TodayHours);
        Assert.False(info.AcceptsDelivery);

        _f.Clock.UtcNow = DateTimeOffset.Parse("2026-12-07T00:00:00Z"); // Monday 03:00 local
        var closed = await _s.InScopeAsync<RestaurantInfoService, RestaurantInfoDto>(_s.Napoli, r => r.GetInfoAsync(Ct));
        Assert.False(closed.IsOpenNow);
    }
}
