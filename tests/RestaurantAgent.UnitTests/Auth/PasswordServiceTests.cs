using RestaurantAgent.Infrastructure.Auth;

namespace RestaurantAgent.UnitTests.Auth;

public class PasswordServiceTests
{
    [Fact]
    public void Hash_is_not_plaintext_and_verifies()
    {
        var service = new PasswordService();
        var hash = service.Hash("Sifre123!");
        Assert.DoesNotContain("Sifre123!", hash);
        Assert.True(service.Verify(hash, "Sifre123!"));
        Assert.False(service.Verify(hash, "Sifre124!"));
    }
}
