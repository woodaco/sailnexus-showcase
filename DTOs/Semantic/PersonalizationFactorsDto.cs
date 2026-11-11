using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Personalization factors used for generating recommendations
/// </summary>
public class PersonalizationFactorsDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// User behavior weight (0.0 - 1.0)
    /// </summary>
    public decimal UserBehaviorWeight { get; set; }

    /// <summary>
    /// Search history weight (0.0 - 1.0)
    /// </summary>
    public decimal SearchHistoryWeight { get; set; }

    /// <summary>
    /// Preference matching weight (0.0 - 1.0)
    /// </summary>
    public decimal PreferenceWeight { get; set; }

    /// <summary>
    /// Market trends weight (0.0 - 1.0)
    /// </summary>
    public decimal MarketTrendsWeight { get; set; }

    /// <summary>
    /// Social signals weight (0.0 - 1.0)
    /// </summary>
    public decimal SocialSignalsWeight { get; set; }

    /// <summary>
    /// Budget constraints factor (0.0 - 1.0)
    /// </summary>
    public decimal BudgetConstraintFactor { get; set; }

    /// <summary>
    /// Location preference factor (0.0 - 1.0)
    /// </summary>
    public decimal LocationPreferenceFactor { get; set; }

    /// <summary>
    /// Time sensitivity factor (0.0 - 1.0)
    /// </summary>
    public decimal TimeSensitivityFactor { get; set; }

    /// <summary>
    /// Previous interaction patterns
    /// </summary>
    public List<string> InteractionPatterns { get; set; } = new();

    /// <summary>
    /// Preferred boat categories
    /// </summary>
    public List<string> PreferredCategories { get; set; } = new();

    /// <summary>
    /// Avoided features or characteristics
    /// </summary>
    public List<string> AvoidedFeatures { get; set; } = new();

    public List<string> SeasonalPreferences { get; set; } = new();

    /// <summary>
    /// Custom personalization rules
    /// </summary>
    public Dictionary<string, object> CustomRules { get; set; } = new();

    /// <summary>
    /// When these factors were calculated
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When these factors were last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}