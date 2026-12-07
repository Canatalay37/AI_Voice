using Microsoft.OpenApi;
using RestaurantAgent.API.Middleware;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace RestaurantAgent.API.Swagger;

/// <summary>Shows the X-Tenant-Id header on every /api/admin operation in Swagger UI.</summary>
public sealed class TenantHeaderOperationFilter : IOperationFilter
{
    public void Apply(OpenApiOperation operation, OperationFilterContext context)
    {
        if (context.ApiDescription.RelativePath?.StartsWith("api/admin", StringComparison.OrdinalIgnoreCase) != true)
            return;

        operation.Parameters ??= [];
        operation.Parameters.Add(new OpenApiParameter
        {
            Name = TenantHeaderMiddleware.HeaderName,
            In = ParameterLocation.Header,
            Required = true,
            Description = "Restoran (tenant) kimliği — JWT gelene kadar geçici.",
            Schema = new OpenApiSchema { Type = JsonSchemaType.String, Format = "uuid" },
        });
    }
}
