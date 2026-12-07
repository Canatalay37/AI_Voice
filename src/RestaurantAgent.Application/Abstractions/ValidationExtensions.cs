using FluentValidation;

namespace RestaurantAgent.Application.Abstractions;

public static class ValidationExtensions
{
    /// <exception cref="AppException">VALIDATION, with all messages joined.</exception>
    public static async Task ValidateOrThrowAsync<T>(this IValidator<T> validator, T instance, CancellationToken ct)
    {
        var result = await validator.ValidateAsync(instance, ct);
        if (!result.IsValid)
            throw new AppException(ErrorCodes.Validation, string.Join(" ", result.Errors.Select(e => e.ErrorMessage)));
    }
}
