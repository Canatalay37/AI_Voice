using Microsoft.AspNetCore.Mvc.ApplicationModels;

namespace RestaurantAgent.API;

/// <summary>Marks a controller that exists only in the Development environment.</summary>
[AttributeUsage(AttributeTargets.Class)]
public sealed class DevelopmentOnlyAttribute : Attribute;

/// <summary>Outside Development, removes [DevelopmentOnly] controllers so their routes are never mapped.</summary>
public sealed class DevelopmentOnlyConvention(bool isDevelopment) : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        if (isDevelopment) return;
        foreach (var controller in application.Controllers
                     .Where(c => c.Attributes.OfType<DevelopmentOnlyAttribute>().Any()).ToList())
            application.Controllers.Remove(controller);
    }
}
