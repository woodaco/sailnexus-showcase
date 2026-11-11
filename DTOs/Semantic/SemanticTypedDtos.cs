using SailNexus.DTOs.Analytics;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed DTOs to replace Dictionary&lt;string, object&gt; usages in semantic responses
/// </summary>

#region Tuning Parameters

/// <summary>
/// Typed representation of tuning parameters for optimization system
/// </summary>
public class TuningParametersDto
{
    public TuningLimitsDto? CpuLimits { get; set; }
    public TuningLimitsDto? MemoryLimits { get; set; }
    public TuningLimitsDto? ResponseTimeLimits { get; set; }
    public TuningLimitsDto? ThroughputLimits { get; set; }
}

/// <summary>
/// Limits configuration for a tunable parameter
/// </summary>
public class TuningLimitsDto
{
    public double Min { get; set; }
    public double Max { get; set; }
    public double Current { get; set; }
    public double Step { get; set; }
}

#endregion

#region Semantic Analysis Configuration

/// <summary>
/// Configuration options for semantic analysis requests
/// </summary>
public class SemanticAnalysisConfigDto
{
    public string? AnalysisMode { get; set; }
    public int? MaxIterations { get; set; }
    public double? ConfidenceThreshold { get; set; }
    public bool IncludeDebugInfo { get; set; }
    public List<string>? TargetFields { get; set; }
}

#endregion

#region Duplicate Detection

/// <summary>
/// Metrics from duplicate detection operation
/// </summary>
public class DuplicateDetectionMetricsDto
{
    public int TotalCompared { get; set; }
    public int DuplicatesFound { get; set; }
    public double AverageSimilarity { get; set; }
    public double ProcessingTimeMs { get; set; }
}

#endregion

#region Test Results

/// <summary>
/// Results from semantic testing operations
/// </summary>
public class TestResultsDto
{
    public int TotalTests { get; set; }
    public int Passed { get; set; }
    public int Failed { get; set; }
    public double SuccessRate { get; set; }
    public Dictionary<string, TestCaseResultDto> TestCases { get; set; } = new();
}

/// <summary>
/// Individual test case result
/// </summary>
public class TestCaseResultDto
{
    public bool Passed { get; set; }
    public string? Message { get; set; }
    public double ExecutionTimeMs { get; set; }
}

#endregion

#region Validation

/// <summary>
/// Options for validation operations
/// </summary>
public class ValidationOptionsDto
{
    public bool ValidateSchema { get; set; } = true;
    public bool ValidateConstraints { get; set; } = true;
    public bool ValidateReferences { get; set; } = true;
    public int? MaxErrors { get; set; }
    public List<string>? SkipRules { get; set; }
}

/// <summary>
/// Results from validation operations
/// </summary>
public class ValidationResultsDto
{
    public bool IsValid { get; set; }
    public int TotalChecks { get; set; }
    public int PassedChecks { get; set; }
    public int FailedChecks { get; set; }
    public List<ValidationErrorDto> Errors { get; set; } = new();
}

/// <summary>
/// Individual validation error
/// </summary>
public class ValidationErrorDto
{
    public string Code { get; set; } = "";
    public string Message { get; set; } = "";
    public string? Field { get; set; }
    public string Severity { get; set; } = "Error";
}

#endregion

#region Learning

/// <summary>
/// Metadata for learning requests
/// </summary>
public class LearningRequestMetadataDto
{
    public string? Source { get; set; }
    public string? SessionId { get; set; }
    public DateTime? Timestamp { get; set; }
    public Dictionary<string, string>? Tags { get; set; }
}

/// <summary>
/// Metrics from learning operations
/// </summary>
public class LearningMetricsDto
{
    public double AccuracyBefore { get; set; }
    public double AccuracyAfter { get; set; }
    public double ImprovementPercent { get; set; }
    public int SamplesUsed { get; set; }
    public double TrainingTimeMs { get; set; }
}

#endregion

#region Market Insights

/// <summary>
/// Strongly-typed market insights data
/// Uses InvestmentOpportunityDto and CompetitiveLandscapeDto from the Semantic namespace.
/// </summary>
public class MarketInsightsDataDto
{
    public MarketTrendSummaryDto? TrendSummary { get; set; }
    public List<MarketSegmentInsightDto> SegmentInsights { get; set; } = new();
    public List<PriceInsightDto> PriceInsights { get; set; } = new();
    public List<InvestmentOpportunityDto> InvestmentOpportunities { get; set; } = new();
    public CompetitiveLandscapeDto? CompetitiveLandscape { get; set; }
}

/// <summary>
/// Summary of market trends
/// </summary>
public class MarketTrendSummaryDto
{
    public string OverallTrend { get; set; } = "";
    public double TrendStrength { get; set; }
    public string TrendDirection { get; set; } = "";
    public List<string> KeyDrivers { get; set; } = new();
}

/// <summary>
/// Insight for a market segment
/// </summary>
public class MarketSegmentInsightDto
{
    public string SegmentName { get; set; } = "";
    public double MarketShare { get; set; }
    public double GrowthRate { get; set; }
    public string Outlook { get; set; } = "";
}

/// <summary>
/// Price-related insight
/// </summary>
public class PriceInsightDto
{
    public string Category { get; set; } = "";
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public double PriceChangePercent { get; set; }
    public string PriceTrend { get; set; } = "";
}

#endregion
