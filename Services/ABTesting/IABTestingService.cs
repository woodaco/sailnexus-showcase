using SailNexus.Models.Testing;

namespace SailNexus.Services.ABTesting;
public interface IABTestingService
{
    Task<ExperimentVariant?> GetVariantForUserAsync(int userId, string experimentId);

    Task RecordEventAsync(
        int userId,
        string experimentId,
        string eventType,
        decimal metricValue = 1.0m,
        Dictionary<string, object>? context = null);

    Task<StatisticalSignificanceResult> CalculateSignificanceAsync(string experimentId);
    Task<ExperimentConfiguration?> GetExperimentAsync(string experimentId);
    Task<List<ExperimentConfiguration>> GetRunningExperimentsAsync();

    Task<ExperimentConfiguration> CreateExperimentAsync(
        string experimentId,
        string name,
        string targetMetric,
        List<CreateVariantRequest> variants,
        string? description = null,
        decimal trafficAllocation = 1.0m,
        int minSampleSize = 100);

    Task<bool> StartExperimentAsync(string experimentId);

    Task<bool> StopExperimentAsync(string experimentId);

    Task<bool> IsUserInExperimentAsync(int userId, string experimentId);
    Task<RecommendationStrategyConfig> GetRecommendationStrategyConfigAsync(int userId);
}

/// <summary>
/// Result of statistical significance calculation
/// </summary>
public class StatisticalSignificanceResult
{
    public string ExperimentId { get; set; } = "";
    public bool IsSignificant { get; set; }
    public decimal PValue { get; set; }
    public decimal ConfidenceLevel { get; set; }
    public string WinningVariant { get; set; } = "";
    public decimal LiftPercentage { get; set; }
    public int TotalSampleSize { get; set; }
    public Dictionary<string, VariantStatistics> VariantStats { get; set; } = new();
    public string Recommendation { get; set; } = "";
}

/// <summary>
/// Statistics for a single variant
/// </summary>
public class VariantStatistics
{
    public string VariantId { get; set; } = "";
    public int SampleSize { get; set; }
    public int Conversions { get; set; }
    public decimal ConversionRate { get; set; }
    public decimal StandardError { get; set; }
    public decimal ConfidenceIntervalLow { get; set; }
    public decimal ConfidenceIntervalHigh { get; set; }
}

/// <summary>
/// Request for creating an experiment variant
/// </summary>
public class CreateVariantRequest
{
    public string VariantId { get; set; } = "";
    public string Name { get; set; } = "";
    public decimal TrafficWeight { get; set; } = 0.5m;
    public bool IsControl { get; set; } = false;
    public string? StrategyConfiguration { get; set; }
    public string? Description { get; set; }
}

/// <summary>
/// Configuration for recommendation strategy based on A/B test
/// </summary>
public class RecommendationStrategyConfig
{
    public string? ExperimentId { get; set; }
    public string? VariantId { get; set; }
    public string Strategy { get; set; } = "default";
    public decimal? CollaborativeWeight { get; set; }
    public decimal? ContentBasedWeight { get; set; }
    public decimal? MarketBasedWeight { get; set; }
    public bool UsePersonalization { get; set; } = true;
    public Dictionary<string, object> AdditionalConfig { get; set; } = new();
}
