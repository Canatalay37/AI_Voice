using System.Text.RegularExpressions;
using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.Application.Cart;

public static partial class PhoneNumber
{
    /// <summary>Turkish mobile numbers: 05XXXXXXXXX, 5XXXXXXXXX or +905XXXXXXXXX (spaces, dashes, parentheses ignored) → +905XXXXXXXXX.</summary>
    /// <exception cref="AppException">VALIDATION for any other format.</exception>
    public static string NormalizeTurkish(string raw)
    {
        var compact = Separators().Replace(raw.Trim(), "");
        var national = compact switch
        {
            _ when compact.StartsWith("+90") => compact[3..],
            _ when compact.StartsWith('0') => compact[1..],
            _ => compact,
        };
        if (!Mobile().IsMatch(national))
            throw new AppException(ErrorCodes.Validation,
                "Telefon numarası geçersiz. 05XX XXX XX XX biçiminde bir cep telefonu numarası girin.");
        return "+90" + national;
    }

    [GeneratedRegex(@"[\s\-().]")]
    private static partial Regex Separators();

    [GeneratedRegex(@"^5\d{9}$")]
    private static partial Regex Mobile();
}
