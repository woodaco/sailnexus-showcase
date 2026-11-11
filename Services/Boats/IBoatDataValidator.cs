using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Boats;
public interface IBoatDataValidator
{
    Task<BoatDataValidationResult> ValidateBoatDataAsync(
        BoatDto data,
        CancellationToken cancellationToken = default);

    Task<PerformanceValidationResult> ValidatePerformanceCalculationsAsync(BoatDto data);

    Task<ConsistencyValidationResult> ValidateDataConsistencyAsync(
        BoatDto data,
        List<BoatDto>? similarBoats = null);

    Task<BoatDto> NormalizeBoatDataAsync(BoatDto data);
}

/// <summary>
/// Result of boat data validation
/// </summary>
public class BoatDataValidationResult
{
    public bool IsValid { get; set; }
    public decimal QualityScore { get; set; } // 0-100 score
    public int ErrorCount { get; set; }
    public int WarningCount { get; set; }
    public bool RequiresManualReview { get; set; }

    public List<BoatDataValidationIssue> Issues { get; set; } = new();
    public PerformanceValidationResult? PerformanceValidation { get; set; }
    public ConsistencyValidationResult? ConsistencyValidation { get; set; }

    public Dictionary<string, decimal> FieldQualityScores { get; set; } = new();
    public List<string> RecommendedImprovements { get; set; } = new();
}

/// <summary>
/// Individual validation issue
/// </summary>
public class BoatDataValidationIssue
{
    public required string FieldName { get; set; }
    public required string IssueType { get; set; } // "Missing", "Invalid", "Outlier", "Inconsistent"
    public required string Description { get; set; }
    public BoatDataValidationSeverity Severity { get; set; }
    public string? SuggestedFix { get; set; }
    public object? CurrentValue { get; set; }
    public object? SuggestedValue { get; set; }
}

/// <summary>
/// Severity levels for validation issues
/// </summary>
public enum BoatDataValidationSeverity
{
    Info = 1,
    Warning = 2,
    Error = 3,
    Critical = 4
}

/// <summary>
/// Result of performance calculation validation
/// </summary>
public class PerformanceValidationResult
{
    public bool IsValid { get; set; }
    public List<PerformanceCalculationIssue> Issues { get; set; } = new();

    // Validated/corrected calculations
    public decimal? ValidatedComfortRatio { get; set; }
    public decimal? ValidatedCapsizeScreening { get; set; }
    public decimal? ValidatedDisplacementLengthRatio { get; set; }
    public decimal? ValidatedSailAreaDisplacementRatio { get; set; }
    public decimal? ValidatedHullSpeed { get; set; }
}

/// <summary>
/// Issue with performance calculations
/// </summary>
public class PerformanceCalculationIssue
{
    public required string CalculationType { get; set; } // "ComfortRatio", "D/L"
    public required string Issue { get; set; }
    public decimal? ScrapedValue { get; set; }
    public decimal? CalculatedValue { get; set; }
    public decimal? Difference { get; set; }
    public bool IsSignificantDifference { get; set; }
}

/// <summary>
/// Result of data consistency validation
/// </summary>
public class ConsistencyValidationResult
{
    public bool IsConsistent { get; set; }
    public List<ConsistencyIssue> Issues { get; set; } = new();
    public OutlierAnalysis? OutlierAnalysis { get; set; }
    public decimal ConsistencyScore { get; set; } // 0-100
}

/// <summary>
/// Data consistency issue
/// </summary>
public class ConsistencyIssue
{
    public required string Description { get; set; }
    public List<string> AffectedFields { get; set; } = new();
    public BoatDataValidationSeverity Severity { get; set; }
    public string? Explanation { get; set; }
}

/// <summary>
/// Analysis of outlier values compared to similar boats
/// </summary>
public class OutlierAnalysis
{
    public List<OutlierField> OutlierFields { get; set; } = new();
    public int ComparisonBoatCount { get; set; }
    public decimal OverallOutlierScore { get; set; } // Higher = more outliers
}

/// <summary>
/// Field that appears to be an outlier
/// </summary>
public class OutlierField
{
    public required string FieldName { get; set; }
    public required decimal Value { get; set; }
    public decimal MedianValue { get; set; }
    public decimal StandardDeviation { get; set; }
    public decimal ZScore { get; set; } // How many standard deviations from mean
    public bool IsSignificantOutlier { get; set; } // |Z-score| > 2.5
    public string? PossibleExplanation { get; set; }
}
