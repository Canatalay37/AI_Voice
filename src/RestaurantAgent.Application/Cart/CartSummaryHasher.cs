using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace RestaurantAgent.Application.Cart;

/// <summary>
/// Fingerprint of what the customer was told: every field except Version and MissingDetails.
/// If the menu price, an option delta or the delivery fee changes, the hash changes.
/// </summary>
public static class CartSummaryHasher
{
    public static string Compute(CartSummary summary)
    {
        var canonical = summary with { Version = 0, MissingDetails = [] };
        var json = JsonSerializer.SerializeToUtf8Bytes(canonical);
        return Convert.ToHexStringLower(SHA256.HashData(json));
    }
}
