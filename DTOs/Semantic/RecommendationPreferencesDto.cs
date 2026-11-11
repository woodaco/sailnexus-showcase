namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for user preferences used when generating personalized recommendations.
/// Distinct from the app-wide <see cref="SailNexus.DTOs.Common.UserPreferencesDto"/>
/// which captures currency, units, notifications, privacy, and display.
/// </summary>
public class RecommendationPreferencesDto
{
    public List<string> PreferredBoatTypes { get; set; } = new();

    /// <summary>
    /// Minimum budget
    /// </summary>
    public decimal? BudgetMin { get; set; }

    /// <summary>
    /// Maximum budget
    /// </summary>
    public decimal? BudgetMax { get; set; }

    public List<string> PreferredLocations { get; set; } = new();

    /// <summary>
    /// Minimum boat length in feet
    /// </summary>
    public decimal? MinLength { get; set; }

    /// <summary>
    /// Maximum boat length in feet
    /// </summary>
    public decimal? MaxLength { get; set; }

    /// <summary>
    /// Minimum year
    /// </summary>
    public int? MinYear { get; set; }

    /// <summary>
    /// Maximum year
    /// </summary>
    public int? MaxYear { get; set; }

    public List<string> PreferredMakes { get; set; } = new();

    public List<string> RequiredFeatures { get; set; } = new();

    /// <summary>
    /// Deal-breakers or exclusions
    /// </summary>
    public List<string> Exclusions { get; set; } = new();

    /// <summary>
    /// Experience level (beginner, intermediate, advanced)
    /// </summary>
    public string? ExperienceLevel { get; set; }

    /// <summary>
    /// Intended use (cruising, racing, liveaboard, etc.)
    /// </summary>
    public string? IntendedUse { get; set; }

    /// <summary>
    /// Importance of price (1-10)
    /// </summary>
    public int? PriceImportance { get; set; }

    /// <summary>
    /// Importance of condition (1-10)
    /// </summary>
    public int? ConditionImportance { get; set; }

    /// <summary>
    /// Importance of location (1-10)
    /// </summary>
    public int? LocationImportance { get; set; }

    /// <summary>
    /// Previous boats owned
    /// </summary>
    public List<string> PreviousBoats { get; set; } = new();

    /// <summary>
    /// Search history patterns
    /// </summary>
    public List<string> SearchPatterns { get; set; } = new();
}