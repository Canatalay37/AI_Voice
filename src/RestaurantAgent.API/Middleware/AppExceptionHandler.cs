using Microsoft.AspNetCore.Diagnostics;
using RestaurantAgent.Application.Abstractions;

namespace RestaurantAgent.API.Middleware;

/// <summary>AppException → ProblemDetails with its status and code; anything else → 500 without details.</summary>
public sealed class AppExceptionHandler(ILogger<AppExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        if (exception is AppException app)
        {
            await ProblemWriter.WriteAsync(context, app.StatusCode, app.Message, app.Code);
            return true;
        }

        logger.LogError(exception, "Unhandled exception for {Path}", context.Request.Path);
        await ProblemWriter.WriteAsync(context, StatusCodes.Status500InternalServerError,
            "Beklenmeyen bir hata oluştu.", "INTERNAL_ERROR");
        return true;
    }
}
