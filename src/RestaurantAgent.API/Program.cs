using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantAgent.API;
using RestaurantAgent.API.Middleware;
using RestaurantAgent.API.Swagger;
using RestaurantAgent.Application;
using RestaurantAgent.Application.Abstractions;
using RestaurantAgent.Infrastructure;
using RestaurantAgent.Infrastructure.AI;
using RestaurantAgent.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.Configure<OrderingOptions>(builder.Configuration.GetSection(OrderingOptions.Section));
builder.Services.Configure<OpenAiOptions>(builder.Configuration.GetSection(OpenAiOptions.Section));
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddExceptionHandler<AppExceptionHandler>();
builder.Services.AddProblemDetails();

builder.Services.AddControllers(o => o.Conventions.Add(new DevelopmentOnlyConvention(builder.Environment.IsDevelopment())))
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()))
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = ctx =>
    {
        // Malformed bodies get the same shape as service-level validation errors.
        var problem = new ValidationProblemDetails(ctx.ModelState) { Status = 400, Title = "Geçersiz istek." };
        problem.Extensions["code"] = ErrorCodes.Validation;
        return new BadRequestObjectResult(problem);
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o => o.OperationFilter<TenantHeaderOperationFilter>());

var app = builder.Build();

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
    if (!string.Equals(app.Configuration["Seed:Enabled"], "false", StringComparison.OrdinalIgnoreCase))
        await DevSeeder.SeedAsync(db, CancellationToken.None);
}

app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    // Dev-only test chat page; static files are not served at all outside Development.
    app.UseStaticFiles();
    app.MapGet("/chat", (IWebHostEnvironment env) =>
        Results.File(Path.Combine(env.WebRootPath, "chat.html"), "text/html; charset=utf-8"));
}

app.UseMiddleware<TenantHeaderMiddleware>();
app.MapControllers();

app.Run();

public partial class Program;
