using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Infrastructure;

namespace SailNexus.Models.Configuration;

/// <summary>
/// System-wide configuration for quality thresholds used in data validation,
/// scraper quality assessment, and listing verification processes.
/// </summary>
public class QualityThresholdsConfiguration
{
    /// <summary>
    /// Primary key for the configuration record.
    /// </summary>
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Quality threshold specifically for sailboat listings.
    /// Listings with quality scores below this value may be flagged for review.
    /// Range: 0-100, where higher values indicate stricter quality requirements.
    /// </summary>
    [Column(TypeName = "real")]
    public float SailboatQualityThreshold { get; set; } = 25.0f;

    /// <summary>
    /// General quality threshold applied to all listing types when no specific threshold exists.
    /// This serves as the default fallback threshold for quality assessments.
    /// Range: 0-100, where higher values indicate stricter quality requirements.
    /// </summary>
    [Column(TypeName = "real")]
    public float GeneralQualityThreshold { get; set; } = 35.0f;

    /// <summary>
    /// Quality threshold for standard boat listings (non-yacht, non-sailboat).
    /// Used for motorboats, fishing boats, and other general boat types.
    /// Range: 0-100, where higher values indicate stricter quality requirements.
    /// </summary>
    [Column(TypeName = "real")]
    public float BoatListingThreshold { get; set; } = 25.0f;

    /// <summary>
    /// Quality threshold specifically for yacht listings.
    /// Yachts may have different quality requirements due to higher price points.
    /// Range: 0-100, where higher values indicate stricter quality requirements.
    /// </summary>
    [Column(TypeName = "real")]
    public float YachtListingThreshold { get; set; } = 25.0f;

    /// <summary>
    /// Minimum confidence score required for a data extraction or analysis result to be accepted.
    /// Results below this threshold are considered unreliable and may be rejected.
    /// Range: 0.0-1.0, where 1.0 indicates complete confidence.
    /// </summary>
    [Column(TypeName = "real")]
    public float MinConfidenceScore { get; set; } = 0.5f;

    /// <summary>
    /// Threshold for determining if a confidence score is valid for comparison purposes.
    /// Scores below this value are considered too low to be meaningful.
    /// Range: 0.0-1.0, used to filter out noise in confidence assessments.
    /// </summary>
    [Column(TypeName = "real")]
    public float ConfidenceValidityThreshold { get; set; } = 0.2f;

    /// <summary>
    /// Minimum success rate required for a scraper to be considered healthy.
    /// Scrapers falling below this threshold may be flagged for review or disabled.
    /// Range: 0.0-1.0, where 1.0 indicates 100% success rate.
    /// </summary>
    [Column(TypeName = "real")]
    public float SuccessRateThreshold { get; set; } = 0.8f;

    /// <summary>
    /// Minimum success rate for individual field extraction within a scraper.
    /// Fields with extraction rates below this threshold may trigger selector updates.
    /// Range: 0.0-1.0, where 1.0 indicates 100% field extraction success.
    /// </summary>
    [Column(TypeName = "real")]
    public float FieldSuccessRateThreshold { get; set; } = 0.6f;

    /// <summary>
    /// Minimum valid year for boat manufacturing date validation.
    /// Listings with years before this value are flagged as potentially invalid.
    /// </summary>
    public int MinimumYear { get; set; } = 1950;

    /// <summary>
    /// Maximum valid year for boat manufacturing date validation.
    /// Listings with years after this value are flagged as potentially invalid.
    /// Should be set slightly in the future to accommodate new model announcements.
    /// </summary>
    public int MaximumYear { get; set; } = 2030;

    /// <summary>
    /// Extraction auto-approval threshold.
    /// Extractions with quality scores at or above this value are automatically approved.
    /// Range: 0.0-1.0, where 1.0 indicates perfect quality.
    /// </summary>
    [Column(TypeName = "real")]
    public float ExtractionAutoApprovalThreshold { get; set; } = 0.9f;

    /// <summary>
    /// Extraction review threshold.
    /// Extractions with quality scores between this value and the auto-approval threshold
    /// are queued for manual review.
    /// Range: 0.0-1.0, should be less than ExtractionAutoApprovalThreshold.
    /// </summary>
    [Column(TypeName = "real")]
    public float ExtractionReviewThreshold { get; set; } = 0.7f;

    /// <summary>
    /// Extraction rejection threshold.
    /// Extractions with quality scores below this value are automatically rejected.
    /// Range: 0.0-1.0, should be less than ExtractionReviewThreshold.
    /// </summary>
    [Column(TypeName = "real")]
    public float ExtractionRejectionThreshold { get; set; } = 0.3f;

    /// <summary>
    /// Minimum valid price for boat listings in the system currency.
    /// Listings with prices below this value are flagged as potentially invalid or spam.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MinPrice { get; set; } = 0m;

    /// <summary>
    /// Maximum valid price for boat listings in the system currency.
    /// Listings with prices above this value are flagged as potentially invalid.
    /// Default accommodates luxury superyachts.
    /// </summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal MaxPrice { get; set; } = 100000000m;

    /// <summary>
    /// Minimum valid boat length in feet.
    /// Listings with lengths below this value are flagged as potentially invalid.
    /// </summary>
    [Column(TypeName = "decimal(10,2)")]
    public decimal MinLength { get; set; } = 10m;

    /// <summary>
    /// Maximum valid boat length in feet.
    /// Listings with lengths above this value are flagged as potentially invalid.
    /// Default accommodates the largest superyachts.
    /// </summary>
    [Column(TypeName = "decimal(10,2)")]
    public decimal MaxLength { get; set; } = 200m;

    /// <summary>
    /// JSON array of field names that are required for a listing to be considered valid.
    /// Listings missing any of these fields may be flagged for review.
    /// Example: ["title", "price", "length", "year"]
    /// </summary>
    [MaxLength(1000)]
    public string RequiredFields { get; set; } = "[\"title\", \"price\"]";

    /// <summary>
    /// Timestamp when this configuration record was created.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Timestamp when this configuration record was last updated.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Gets the required fields as a parsed list of strings.
    /// Returns an empty list if parsing fails.
    /// </summary>
    /// <returns>List of required field names.</returns>
    [NotMapped]
    public List<string> RequiredFieldsList
    {
        get => SafeJson.TryDeserializeOr(RequiredFields, new List<string>());
        set => RequiredFields = SafeJson.Serialize(value);
    }
}
