using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Enums;

namespace SailNexus.Services.DataQuality;

public class QualityThresholdService : IQualityThresholdService
{
    // Comparison status labels
    private const string StatusExcellent = "Excellent";
    private const string StatusGood = "Good";
    private const string StatusAverage = "Average";
    private const string StatusBelowAverage = "Below Average";

    // Performance score weights for the four comparison statuses.
    private const double PerfScoreExcellent = 100.0;
    private const double PerfScoreGood = 85.0;
    private const double PerfScoreAverage = 70.0;
    private const double PerfScoreBelowAverage = 50.0;

    // Severity labels
    private const string SeverityCritical = "Critical";
    private const string SeverityHigh = "High";
    private const string SeverityMedium = "Medium";
    private const string SeverityLow = "Low";

    // Severity ratio cutoffs in DetermineSeverity
    private const double SeverityRatioCritical = 0.5;
    private const double SeverityRatioHigh = 0.3;
    private const double SeverityRatioMedium = 0.1;

    // Threshold-check pass/fail labels
    private const string ThresholdPass = "PASS";
    private const string ThresholdFail = "FAIL";

    // Performance grade boundaries
    private const double GradeABoundary = 90;
    private const double GradeBBoundary = 80;
    private const double GradeCBoundary = 70;
    private const double GradeDBoundary = 60;

    // Compliance score for an empty checks list — vacuously fully compliant.
    private const double EmptyComplianceScore = 100.0;

    private readonly ILogger<QualityThresholdService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;

    // Default quality thresholds
    private readonly Dictionary<string, QualityThreshold> _defaultThresholds = new()
    {
        {
            "OverallQuality",
            new QualityThreshold
            {
                Name = "Overall Quality Score",
                Category = "General",
                MinimumValue = 60.0,
                TargetValue = 80.0,
                ExcellentValue = 90.0,
                Unit = "Percentage",
                Description = "Minimum acceptable overall quality score for listings"
            }
        },
        {
            "Completeness",
            new QualityThreshold
            {
                Name = "Data Completeness",
                Category = "Completeness",
                MinimumValue = 70.0,
                TargetValue = 85.0,
                ExcellentValue = 95.0,
                Unit = "Percentage",
                Description = "Minimum required data completeness score"
            }
        },
        {
            "Accuracy",
            new QualityThreshold
            {
                Name = "Data Accuracy",
                Category = "Accuracy",
                MinimumValue = 80.0,
                TargetValue = 90.0,
                ExcellentValue = 98.0,
                Unit = "Percentage",
                Description = "Minimum required data accuracy score"
            }
        },
        {
            "DuplicateThreshold",
            new QualityThreshold
            {
                Name = "Duplicate Detection Threshold",
                Category = "Duplicates",
                MinimumValue = 0.85,
                TargetValue = 0.90,
                ExcellentValue = 0.95,
                Unit = "Similarity Score",
                Description = "Similarity threshold for duplicate detection"
            }
        },
        {
            "ValidationErrorLimit",
            new QualityThreshold
            {
                Name = "Validation Error Limit",
                Category = "Validation",
                MinimumValue = 5.0,
                TargetValue = 2.0,
                ExcellentValue = 0.0,
                Unit = "Error Count",
                Description = "Maximum allowed validation errors per listing"
            }
        },
        {
            "ImageQuality",
            new QualityThreshold
            {
                Name = "Image Quality",
                Category = "Media",
                MinimumValue = 60.0,
                TargetValue = 80.0,
                ExcellentValue = 95.0,
                Unit = "Percentage",
                Description = "Minimum image quality score for listings"
            }
        },
        {
            "ContentRichness",
            new QualityThreshold
            {
                Name = "Content Richness",
                Category = "Content",
                MinimumValue = 50.0,
                TargetValue = 75.0,
                ExcellentValue = 90.0,
                Unit = "Percentage",
                Description = "Minimum content richness score"
            }
        },
        {
            "DataFreshness",
            new QualityThreshold
            {
                Name = "Data Freshness",
                Category = "Timeliness",
                MinimumValue = 30.0,
                TargetValue = 7.0,
                ExcellentValue = 1.0,
                Unit = "Days",
                Description = "Maximum age of listing data in days"
            }
        }
    };

    private readonly Dictionary<string, QualityBenchmark> _industryBenchmarks = new();

    public QualityThresholdService(
        ILogger<QualityThresholdService> logger,
        IConfiguration configuration,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _configuration = configuration;
        _serviceProvider = serviceProvider;
        LoadCustomThresholds();
        InitializeIndustryBenchmarks();
    }

    public Task<QualityThresholdSet> GetCurrentThresholdsAsync()
    {
        try
        {
            var thresholdSet = new QualityThresholdSet
            {
                Name = "Current Active Thresholds",
                Version = "1.0",
                CreatedAt = DateTime.UtcNow,
                Thresholds = _defaultThresholds.Values.ToDictionary(t => t.Name, t => t),
                Metadata = new Dictionary<string, object>
                {
                    { "Source", "Default Configuration" },
                    { "LastUpdated", DateTime.UtcNow },
                    { "Environment", Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development" }
                }
            };

            return Task.FromResult(thresholdSet);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving current quality thresholds");
            throw;
        }
    }

    public async Task<QualityThresholdSet> UpdateThresholdsAsync(QualityThresholdSet thresholds)
    {
        try
        {
            var validationResult = await ValidateThresholds(thresholds);
            if (!validationResult.IsValid)
            {
                throw new ArgumentException($"Invalid thresholds: {string.Join(", ", validationResult.Issues)}");
            }

            foreach (var threshold in thresholds.Thresholds)
            {
                _defaultThresholds[threshold.Key] = threshold.Value;
            }

            // Save to configuration (in a real implementation, this would persist to database or config store)
            await SaveThresholdsToConfiguration(thresholds);

            _logger.LogInformation("Quality thresholds updated successfully");

            thresholds.LastUpdated = DateTime.UtcNow;
            thresholds.Version = IncrementVersion(thresholds.Version);

            return thresholds;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating quality thresholds");
            throw;
        }
    }

    public Task<QualityBenchmarkComparison> CompareWithBenchmarks(QualityMetricsSnapshot snapshot)
    {
        try
        {
            var comparison = new QualityBenchmarkComparison
            {
                SnapshotDate = snapshot.Timestamp,
                BenchmarkDate = DateTime.UtcNow,
                Comparisons = new List<MetricComparison>()
            };

            foreach (var metric in snapshot.Metrics)
            {
                var benchmark = GetBenchmarkForMetric(metric.Key);
                if (benchmark != null)
                {
                    var metricComparison = new MetricComparison
                    {
                        MetricName = metric.Key,
                        CurrentValue = metric.Value,
                        BenchmarkValue = benchmark.TargetValue,
                        Variance = metric.Value - benchmark.TargetValue,
                        PercentageDifference = benchmark.TargetValue != 0
                            ? ((metric.Value - benchmark.TargetValue) / benchmark.TargetValue) * 100
                            : 0,
                        Status = DetermineComparisonStatus(metric.Value, benchmark),
                        Recommendation = GenerateRecommendation(metric.Value, benchmark)
                    };

                    comparison.Comparisons.Add(metricComparison);
                }
            }

            comparison.OverallPerformance = CalculateOverallPerformance(comparison.Comparisons);
            comparison.PerformanceGrade = DeterminePerformanceGrade(comparison.OverallPerformance);

            return Task.FromResult(comparison);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing metrics with benchmarks");
            throw;
        }
    }

    public Task<QualityThresholdValidationResult> ValidateDataAgainstThresholds(QualityMetricsSnapshot snapshot)
    {
        try
        {
            var result = new QualityThresholdValidationResult
            {
                SnapshotId = snapshot.Id,
                ValidationDate = DateTime.UtcNow,
                ThresholdChecks = new List<ThresholdCheck>(),
                OverallCompliance = true
            };

            foreach (var metric in snapshot.Metrics)
            {
                var threshold = GetThresholdForMetric(metric.Key);
                if (threshold != null)
                {
                    var check = new ThresholdCheck
                    {
                        MetricName = metric.Key,
                        MetricValue = metric.Value,
                        ThresholdValue = threshold.MinimumValue,
                        Passed = IsThresholdMet(metric.Value, threshold),
                        Severity = DetermineSeverity(metric.Value, threshold),
                        Message = GenerateThresholdMessage(metric.Key, metric.Value, threshold)
                    };

                    result.ThresholdChecks.Add(check);

                    if (!check.Passed && check.Severity == DataQualityAlertSeverity.Critical.ToString())
                    {
                        result.OverallCompliance = false;
                    }
                }
            }

            result.ComplianceScore = CalculateComplianceScore(result.ThresholdChecks);
            result.FailedChecks = result.ThresholdChecks.Count(c => !c.Passed);
            result.CriticalFailures = result.ThresholdChecks.Count(c => !c.Passed && c.Severity == DataQualityAlertSeverity.Critical.ToString());

            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating data against thresholds");
            throw;
        }
    }

    // Private helpers

    private void LoadCustomThresholds()
    {
        try
        {
            var customThresholds = _configuration.GetSection(ConfigurationKeys.QualityThresholds).Get<Dictionary<string, QualityThreshold>>();
            if (customThresholds != null)
            {
                foreach (var threshold in customThresholds)
                {
                    _defaultThresholds[threshold.Key] = threshold.Value;
                }
                _logger.LogInformation("Loaded {Count} custom quality thresholds", customThresholds.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load custom thresholds, using defaults");
        }
    }

    private void InitializeIndustryBenchmarks()
    {
        _industryBenchmarks["ListingQuality"] = new QualityBenchmark
        {
            Name = "Industry Standard Listing Quality",
            Category = "General",
            TargetValue = 85.0,
            IndustryAverage = 75.0,
            TopPerformerValue = 95.0,
            Source = "Marine Industry Quality Standards",
            LastUpdated = DateTime.UtcNow.AddDays(-30)
        };

        _industryBenchmarks["DataCompleteness"] = new QualityBenchmark
        {
            Name = "Data Completeness Standard",
            Category = "Completeness",
            TargetValue = 90.0,
            IndustryAverage = 80.0,
            TopPerformerValue = 98.0,
            Source = "Marine Data Quality Council",
            LastUpdated = DateTime.UtcNow.AddDays(-30)
        };
    }

    private Task<ThresholdValidationResult> ValidateThresholds(QualityThresholdSet thresholds)
    {
        var result = new ThresholdValidationResult { IsValid = true, Issues = new List<string>() };

        foreach (var threshold in thresholds.Thresholds.Values)
        {
            if (threshold.MinimumValue > threshold.TargetValue)
            {
                result.IsValid = false;
                result.Issues.Add($"Minimum value cannot be greater than target value for {threshold.Name}");
            }

            if (threshold.TargetValue > threshold.ExcellentValue)
            {
                result.IsValid = false;
                result.Issues.Add($"Target value cannot be greater than excellent value for {threshold.Name}");
            }

            if (threshold.Unit == "Percentage" &&
                (threshold.MinimumValue < 0 || threshold.ExcellentValue > 100))
            {
                result.IsValid = false;
                result.Issues.Add($"Percentage values must be between 0 and 100 for {threshold.Name}");
            }
        }

        return Task.FromResult(result);
    }

    private async Task SaveThresholdsToConfiguration(QualityThresholdSet thresholds)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var config = await context.QualityThresholdsConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync();
            if (config == null)
            {
                config = new Models.Configuration.QualityThresholdsConfiguration { CreatedAt = DateTime.UtcNow };
                context.QualityThresholdsConfigurations.Add(config);
            }

            if (thresholds.Thresholds.TryGetValue("Overall Quality Score", out var overall))
            {
                config.GeneralQualityThreshold = (float)overall.MinimumValue;
            }
            if (thresholds.Thresholds.TryGetValue("Data Completeness", out var completeness))
            {
                config.MinConfidenceScore = (float)(completeness.MinimumValue / 100.0);
            }
            if (thresholds.Thresholds.TryGetValue("Data Accuracy", out var accuracy))
            {
                config.SuccessRateThreshold = (float)(accuracy.MinimumValue / 100.0);
            }

            config.UpdatedAt = DateTime.UtcNow;
            await context.SaveChangesAsync();

            var configProvider = scope.ServiceProvider.GetService<Configuration.IDatabaseConfigurationProvider>();
            configProvider?.InvalidateCache();

            _logger.LogInformation("Quality thresholds saved to database configuration store");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save quality thresholds to database");
            throw;
        }
    }

    private QualityBenchmark? GetBenchmarkForMetric(string metricName)
    {
        return _industryBenchmarks.GetValueOrDefault(metricName);
    }

    private QualityThreshold? GetThresholdForMetric(string metricName)
    {
        return _defaultThresholds.GetValueOrDefault(metricName);
    }

    private string DetermineComparisonStatus(double value, QualityBenchmark benchmark)
    {
        if (value >= benchmark.TopPerformerValue) return StatusExcellent;
        if (value >= benchmark.TargetValue) return StatusGood;
        if (value >= benchmark.IndustryAverage) return StatusAverage;
        return StatusBelowAverage;
    }

    private string GenerateRecommendation(double value, QualityBenchmark benchmark)
    {
        if (value >= benchmark.TargetValue)
        {
            return "Performance meets or exceeds target. Maintain current quality standards.";
        }
        else
        {
            var gap = benchmark.TargetValue - value;
            return $"Performance is {gap:F1} points below target. Focus on improvement initiatives.";
        }
    }

    private double CalculateOverallPerformance(List<MetricComparison> comparisons)
    {
        if (comparisons.Count == 0) return 0.0;

        var performanceScores = comparisons.Select(c =>
        {
            return c.Status switch
            {
                StatusExcellent => PerfScoreExcellent,
                StatusGood => PerfScoreGood,
                StatusAverage => PerfScoreAverage,
                StatusBelowAverage => PerfScoreBelowAverage,
                _ => 0.0
            };
        });

        return performanceScores.Average();
    }

    private string DeterminePerformanceGrade(double performance)
    {
        return performance switch
        {
            >= GradeABoundary => "A",
            >= GradeBBoundary => "B",
            >= GradeCBoundary => "C",
            >= GradeDBoundary => "D",
            _ => "F"
        };
    }

    private bool IsThresholdMet(double value, QualityThreshold threshold)
    {
        // For metrics where lower is better (like error counts), invert the comparison
        if (threshold.Unit == "Error Count" || threshold.Name.Contains("Error"))
        {
            return value <= threshold.MinimumValue;
        }

        return value >= threshold.MinimumValue;
    }

    private string DetermineSeverity(double value, QualityThreshold threshold)
    {
        var gap = Math.Abs(value - threshold.MinimumValue);
        var range = Math.Abs(threshold.ExcellentValue - threshold.MinimumValue);

        if (range == 0) return SeverityLow;

        var severityRatio = gap / range;

        return severityRatio switch
        {
            > SeverityRatioCritical => SeverityCritical,
            > SeverityRatioHigh => SeverityHigh,
            > SeverityRatioMedium => SeverityMedium,
            _ => SeverityLow
        };
    }

    private string GenerateThresholdMessage(string metricName, double value, QualityThreshold threshold)
    {
        var status = IsThresholdMet(value, threshold) ? ThresholdPass : ThresholdFail;
        return $"{metricName}: {value:F2} {threshold.Unit} ({status} - threshold: {threshold.MinimumValue:F2})";
    }

    private double CalculateComplianceScore(List<ThresholdCheck> checks)
    {
        if (checks.Count == 0) return EmptyComplianceScore;

        var passedChecks = checks.Count(c => c.Passed);
        return (passedChecks / (double)checks.Count) * 100;
    }

    private string IncrementVersion(string currentVersion)
    {
        if (Version.TryParse(currentVersion, out var version))
        {
            return new Version(version.Major, version.Minor, version.Build + 1).ToString();
        }
        return "1.0.1";
    }
}
