using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Entity model for user preferences in the semantic intelligence system
/// </summary>
public class UserPreferencesEntity
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the semantic recommendation result that used these preferences
    /// </summary>
    public int SemanticRecommendationResultId { get; set; }
    [ForeignKey(nameof(SemanticRecommendationResultId))]
    public virtual SemanticRecommendationResult? SemanticRecommendationResult { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    /// <summary>
    /// Preferred boat types as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? PreferredBoatTypes { get; set; }

    /// <summary>
    /// Preferred size range minimum (feet)
    /// </summary>
    public int? PreferredSizeMinFeet { get; set; }

    /// <summary>
    /// Preferred size range maximum (feet)
    /// </summary>
    public int? PreferredSizeMaxFeet { get; set; }

    /// <summary>
    /// Budget minimum
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? BudgetMin { get; set; }

    /// <summary>
    /// Budget maximum
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? BudgetMax { get; set; }

    /// <summary>
    /// Currency for budget
    /// </summary>
    [MaxLength(3)]
    public string? Currency { get; set; }

    /// <summary>
    /// Preferred geographic regions as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? PreferredRegions { get; set; }

    /// <summary>
    /// Maximum acceptable age (years)
    /// </summary>
    public int? MaxAge { get; set; }

    /// <summary>
    /// Preferred manufacturers as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? PreferredManufacturers { get; set; }

    /// <summary>
    /// Required features as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? RequiredFeatures { get; set; }

    /// <summary>
    /// Nice-to-have features as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? NiceToHaveFeatures { get; set; }

    /// <summary>
    /// Excluded features as comma-separated list
    /// </summary>
    [Column(TypeName = "text")]
    public string? ExcludedFeatures { get; set; }

    /// <summary>
    /// Intended use (cruising, racing, charter, etc.)
    /// </summary>
    [MaxLength(100)]
    public string? IntendedUse { get; set; }

    /// <summary>
    /// Experience level (Beginner, Intermediate, Advanced, Expert)
    /// </summary>
    [MaxLength(20)]
    public string? ExperienceLevel { get; set; }

    /// <summary>
    /// Risk tolerance (Conservative, Moderate, Aggressive)
    /// </summary>
    [MaxLength(20)]
    public string? RiskTolerance { get; set; }

    public int? InvestmentHorizonMonths { get; set; }

    [MaxLength(100)]
    public string? LiquidityRequirements { get; set; }

    /// <summary>
    /// Maintenance preference (Low, Medium, High)
    /// </summary>
    [MaxLength(20)]
    public string? MaintenancePreference { get; set; }

    /// <summary>
    /// Financing preference (Cash, Financed, Either)
    /// </summary>
    [MaxLength(20)]
    public string? FinancingPreference { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ImportanceWeightsJson { get; set; }

    /// <summary>
    /// Search behavior patterns as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? SearchBehaviorJson { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? HistoricalPreferencesJson { get; set; }

    /// <summary>
    /// When these preferences were created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When these preferences were last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual User? User { get; set; }
}
