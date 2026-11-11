namespace SailNexus.Services.DataQuality;

/// <summary>
/// Threshold + benchmark comparison capability for data-quality metrics.
/// Reads/writes the active threshold set and validates metric snapshots
/// against those thresholds and industry benchmarks.
/// </summary>
public interface IQualityThresholdService
{
    Task<QualityThresholdSet> GetCurrentThresholdsAsync();

    Task<QualityThresholdSet> UpdateThresholdsAsync(QualityThresholdSet thresholds);

    /// <summary>
    /// Compare current metrics with industry benchmarks
    /// </summary>
    /// <param name="snapshot">Quality metrics snapshot</param>
    /// <returns>Benchmark comparison analysis</returns>
    Task<QualityBenchmarkComparison> CompareWithBenchmarks(QualityMetricsSnapshot snapshot);

    Task<QualityThresholdValidationResult> ValidateDataAgainstThresholds(QualityMetricsSnapshot snapshot);
}

// Supporting DTOs for thresholds + benchmark comparison.

public class QualityThreshold
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public double MinimumValue { get; set; }
    public double TargetValue { get; set; }
    public double ExcellentValue { get; set; }
    public string Unit { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}

public class QualityThresholdSet
{
    public string Name { get; set; } = "";
    public string Version { get; set; } = "1.0";
    public DateTime CreatedAt { get; set; }
    public DateTime LastUpdated { get; set; }
    public Dictionary<string, QualityThreshold> Thresholds { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public class QualityBenchmark
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public double TargetValue { get; set; }
    public double IndustryAverage { get; set; }
    public double TopPerformerValue { get; set; }
    public string Source { get; set; } = "";
    public DateTime LastUpdated { get; set; }
}

/// <summary>
/// Free-form metric-name/value snapshot used by the quality benchmark service.
/// Distinct from the <see cref="SailNexus.DTOs.Analytics.QualityMetrics"/> DTO,
/// which describes listing-level quality stats (dealer vs private seller, photo score).
/// </summary>
public class QualityMetricSnapshot
{
    public Dictionary<string, double> Values { get; set; } = new();
    public DateTime Timestamp { get; set; }
    public string Source { get; set; } = "";
}

public class QualityMetricsSnapshot
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public DateTime Timestamp { get; set; }
    public Dictionary<string, double> Metrics { get; set; } = new();
    public string Source { get; set; } = "";
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public class QualityBenchmarkComparison
{
    public DateTime SnapshotDate { get; set; }
    public DateTime BenchmarkDate { get; set; }
    public List<MetricComparison> Comparisons { get; set; } = new();
    public double OverallPerformance { get; set; }
    public string PerformanceGrade { get; set; } = "";
}

public class MetricComparison
{
    public string MetricName { get; set; } = "";
    public double CurrentValue { get; set; }
    public double BenchmarkValue { get; set; }
    public double Variance { get; set; }
    public double PercentageDifference { get; set; }
    public string Status { get; set; } = "";
    public string Recommendation { get; set; } = "";
}

public class QualityThresholdValidationResult
{
    public string SnapshotId { get; set; } = "";
    public DateTime ValidationDate { get; set; }
    public List<ThresholdCheck> ThresholdChecks { get; set; } = new();
    public bool OverallCompliance { get; set; }
    public double ComplianceScore { get; set; }
    public int FailedChecks { get; set; }
    public int CriticalFailures { get; set; }
}

public class ThresholdCheck
{
    public string MetricName { get; set; } = "";
    public double MetricValue { get; set; }
    public double ThresholdValue { get; set; }
    public bool Passed { get; set; }
    public string Severity { get; set; } = "";
    public string Message { get; set; } = "";
}

public class ThresholdValidationResult
{
    public bool IsValid { get; set; }
    public List<string> Issues { get; set; } = new();
}
