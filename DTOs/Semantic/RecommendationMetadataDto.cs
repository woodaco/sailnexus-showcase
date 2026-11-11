using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Metadata for recommendation generation and analysis
/// </summary>
public class RecommendationMetadataDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Algorithm version used for recommendations
    /// </summary>
    public string AlgorithmVersion { get; set; } = "";

    public string ModelVersion { get; set; } = "";

    /// <summary>
    /// Features used in the recommendation process
    /// </summary>
    public List<string> FeaturesUsed { get; set; } = new();

    /// <summary>
    /// Data sources consulted for recommendations
    /// </summary>
    public List<string> DataSources { get; set; } = new();

    /// <summary>
    /// Filters applied during recommendation generation
    /// </summary>
    public List<string> FiltersApplied { get; set; } = new();

    /// <summary>
    /// Performance metrics of the recommendation process
    /// </summary>
    public Dictionary<string, decimal> PerformanceMetrics { get; set; } = new();

    /// <summary>
    /// Quality scores for different aspects
    /// </summary>
    public Dictionary<string, decimal> QualityScores { get; set; } = new();

    /// <summary>
    /// A/B test variant used (if applicable)
    /// </summary>
    public string? ABTestVariant { get; set; }

    /// <summary>
    /// Session ID for tracking user interactions
    /// </summary>
    public string? SessionId { get; set; }

    /// <summary>
    /// Request ID for debugging and tracing
    /// </summary>
    public string? RequestId { get; set; }

    /// <summary>
    /// Geographic region this recommendation was generated for
    /// </summary>
    public string? GeographicRegion { get; set; }

    /// <summary>
    /// Time zone of the user when recommendations were generated
    /// </summary>
    public string? UserTimeZone { get; set; }

    /// <summary>
    /// Device type used for the recommendation request
    /// </summary>
    public string? DeviceType { get; set; }

    public string? UserAgent { get; set; }

    /// <summary>
    /// Cache hit/miss information
    /// </summary>
    public bool CacheHit { get; set; }

    /// <summary>
    /// Cache key used (if applicable)
    /// </summary>
    public string? CacheKey { get; set; }

    /// <summary>
    /// Processing stages and their durations
    /// </summary>
    public Dictionary<string, long> ProcessingStages { get; set; } = new();

    /// <summary>
    /// Experiment configurations used
    /// </summary>
    public Dictionary<string, object> ExperimentConfigs { get; set; } = new();

    /// <summary>
    /// Debug information (only populated in debug mode)
    /// </summary>
    public Dictionary<string, object> DebugInfo { get; set; } = new();

    /// <summary>
    /// When this metadata was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}