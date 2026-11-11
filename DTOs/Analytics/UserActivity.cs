namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing user activity preferences and behavior patterns.
/// </summary>
public class UserActivity
{
    /// <summary>
    /// Total number of searches performed by the user.
    /// </summary>
    public int TotalSearches { get; set; }

    /// <summary>
    /// List of boat categories the user frequently views or favorites.
    /// </summary>
    public List<string> FavoriteCategories { get; set; } = new();

    /// <summary>
    /// List of boat manufacturers the user has recently viewed.
    /// </summary>
    public List<string> RecentlyViewedMakes { get; set; } = new();
}