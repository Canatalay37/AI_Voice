namespace RestaurantAgent.Application.Abstractions;

/// <summary>"Ordering" config section.</summary>
public sealed class OrderingOptions
{
    public const string Section = "Ordering";

    /// <summary>Development aid: treat the restaurant as always open.</summary>
    public bool IgnoreOpeningHours { get; set; }
}
