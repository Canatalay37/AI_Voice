using Microsoft.AspNetCore.Mvc;

namespace RestaurantAgent.API.Middleware;

internal static class ProblemWriter
{
    public static Task WriteAsync(HttpContext context, int status, string title, string code)
    {
        var problem = new ProblemDetails { Status = status, Title = title, Instance = context.Request.Path };
        problem.Extensions["code"] = code;
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(problem, (System.Text.Json.JsonSerializerOptions?)null, "application/problem+json");
    }
}
