using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Testing;
using System.Text.Json;

namespace SailNexus.Services.ABTesting;

/// <summary>
/// A/B testing service for running experiments on recommendation strategies.
/// Provides deterministic user assignment, event tracking, and statistical analysis.
/// </summary>
public class ABTestingService : IABTestingService
{
    private readonly SailboatNexusContext _dbContext;
    private readonly ILogger<ABTestingService> _logger;
    private const string RecommendationExperimentPrefix = "recommendation-";

    // Statistical thresholds
    private const decimal SignificancePValueThreshold = 0.05m;   // p < 0.05 → statistically significant
    private const decimal LiftPercentageScale = 100m;            // convert ratio → percent
    private const decimal ConfidenceIntervalZScore95 = 1.96m;    // 95% CI z-multiplier
    private const int HashHexPrefixLength = 8;                   // first 8 hex chars of SHA-256 → uint32
    private const string TrafficAllocationHashSuffix = "_traffic";

    public ABTestingService(
        SailboatNexusContext dbContext,
        ILogger<ABTestingService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<ExperimentVariant?> GetVariantForUserAsync(int userId, string experimentId)
    {
        try
        {
            var experiment = await _dbContext.ExperimentConfigurations
                .Include(e => e.Variants)
                .FirstOrDefaultAsync(e => e.ExperimentId == experimentId);

            if (experiment == null || experiment.Status != ExperimentStatus.Running)
            {
                return null;
            }

            var existingAssignment = await _dbContext.ExperimentAssignments
                .Include(a => a.Variant)
                .FirstOrDefaultAsync(a =>
                    a.ExperimentConfigurationId == experiment.Id &&
                    a.UserId == userId &&
                    a.IsActive);

            if (existingAssignment?.Variant != null)
            {
                return existingAssignment.Variant;
            }

            // Check if user should be in this experiment (traffic allocation)
            if (!ShouldIncludeUser(userId, experimentId, experiment.TrafficAllocation))
            {
                return null;
            }

            var variant = AssignToVariant(userId, experiment);
            if (variant == null)
            {
                return null;
            }

            var assignment = new ExperimentAssignment
            {
                ExperimentConfigurationId = experiment.Id,
                ExperimentVariantId = variant.Id,
                UserId = userId,
                AssignmentHash = ComputeAssignmentHash(userId, experimentId),
                AssignedAt = DateTime.UtcNow,
                IsActive = true
            };

            // Use transaction to ensure assignment and variant counter update atomically
            // Skip transaction for in-memory database (used in tests)
            if (_dbContext.Database.IsInMemory())
            {
                _dbContext.ExperimentAssignments.Add(assignment);
                variant.TotalAssignments++;
                await _dbContext.SaveChangesAsync();
            }
            else
            {
                // Use execution strategy to wrap transaction for SQL Server retry support
                var strategy = _dbContext.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    using var transaction = await _dbContext.Database.BeginTransactionAsync();
                    try
                    {
                        _dbContext.ExperimentAssignments.Add(assignment);

                        variant.TotalAssignments++;

                        await _dbContext.SaveChangesAsync();
                        await transaction.CommitAsync();
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                });
            }

            _logger.LogDebug(
                "Assigned user {UserId} to variant {VariantId} in experiment {ExperimentId}",
                userId, variant.VariantId, experimentId);

            return variant;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get variant for user {UserId} in experiment {ExperimentId}",
                userId, experimentId);
            return null;
        }
    }

    public async Task RecordEventAsync(
        int userId,
        string experimentId,
        string eventType,
        decimal metricValue = 1.0m,
        Dictionary<string, object>? context = null)
    {
        try
        {
            var assignment = await _dbContext.ExperimentAssignments
                .Include(a => a.Variant)
                .FirstOrDefaultAsync(a =>
                    a.Experiment!.ExperimentId == experimentId &&
                    a.UserId == userId &&
                    a.IsActive);

            if (assignment?.Variant == null)
            {
                _logger.LogDebug(
                    "No active assignment for user {UserId} in experiment {ExperimentId}",
                    userId, experimentId);
                return;
            }

            // Record the event
            var result = new ExperimentResult
            {
                ExperimentVariantId = assignment.ExperimentVariantId,
                ExperimentAssignmentId = assignment.Id,
                EventType = eventType,
                MetricValue = metricValue,
                EventContext = context != null ? JsonSerializer.Serialize(context) : null,
                RecordedAt = DateTime.UtcNow
            };

            // Use transaction to ensure result and variant statistics update atomically
            // Skip transaction for in-memory database (used in tests)
            if (_dbContext.Database.IsInMemory())
            {
                _dbContext.ExperimentResults.Add(result);

                if (eventType == "conversion" && metricValue > 0)
                {
                    assignment.Variant.TotalConversions++;
                    assignment.Variant.ConversionRate = assignment.Variant.TotalAssignments > 0
                        ? (decimal)assignment.Variant.TotalConversions / assignment.Variant.TotalAssignments
                        : 0;
                }

                await _dbContext.SaveChangesAsync();
            }
            else
            {
                // Use execution strategy to wrap transaction for SQL Server retry support
                var strategy = _dbContext.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    using var transaction = await _dbContext.Database.BeginTransactionAsync();
                    try
                    {
                        _dbContext.ExperimentResults.Add(result);

                        if (eventType == "conversion" && metricValue > 0)
                        {
                            assignment.Variant.TotalConversions++;
                            assignment.Variant.ConversionRate = assignment.Variant.TotalAssignments > 0
                                ? (decimal)assignment.Variant.TotalConversions / assignment.Variant.TotalAssignments
                                : 0;
                        }

                        await _dbContext.SaveChangesAsync();
                        await transaction.CommitAsync();
                    }
                    catch
                    {
                        await transaction.RollbackAsync();
                        throw;
                    }
                });
            }

            _logger.LogDebug(
                "Recorded {EventType} event for user {UserId} in experiment {ExperimentId}",
                eventType, userId, experimentId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record event for user {UserId} in experiment {ExperimentId}",
                userId, experimentId);
        }
    }

    public async Task<StatisticalSignificanceResult> CalculateSignificanceAsync(string experimentId)
    {
        try
        {
            var experiment = await _dbContext.ExperimentConfigurations
                .Include(e => e.Variants)
                    .ThenInclude(v => v.Results)
                .FirstOrDefaultAsync(e => e.ExperimentId == experimentId);

            if (experiment == null)
            {
                return new StatisticalSignificanceResult
                {
                    ExperimentId = experimentId,
                    Recommendation = "Experiment not found"
                };
            }

            var variantStats = new Dictionary<string, VariantStatistics>();
            ExperimentVariant? controlVariant = null;
            ExperimentVariant? bestTreatment = null;
            decimal bestConversionRate = 0;

            foreach (var variant in experiment.Variants)
            {
                var stats = CalculateVariantStatistics(variant);
                variantStats[variant.VariantId] = stats;

                if (variant.IsControl)
                {
                    controlVariant = variant;
                }
                else if (stats.ConversionRate > bestConversionRate)
                {
                    bestConversionRate = stats.ConversionRate;
                    bestTreatment = variant;
                }
            }

            // Calculate statistical significance (simplified Z-test for proportions)
            var isSignificant = false;
            var pValue = 1.0m;
            var liftPercentage = 0m;
            var winningVariant = "";
            var recommendation = "";

            if (controlVariant != null && bestTreatment != null)
            {
                var controlStats = variantStats[controlVariant.VariantId];
                var treatmentStats = variantStats[bestTreatment.VariantId];

                if (controlStats.SampleSize >= experiment.MinSampleSize &&
                    treatmentStats.SampleSize >= experiment.MinSampleSize)
                {
                    var (zScore, calculatedPValue) = CalculateZTestForProportions(
                        controlStats.ConversionRate, controlStats.SampleSize,
                        treatmentStats.ConversionRate, treatmentStats.SampleSize);

                    pValue = calculatedPValue;
                    isSignificant = pValue < SignificancePValueThreshold;

                    if (controlStats.ConversionRate > 0)
                    {
                        liftPercentage = ((treatmentStats.ConversionRate - controlStats.ConversionRate)
                            / controlStats.ConversionRate) * LiftPercentageScale;
                    }

                    winningVariant = treatmentStats.ConversionRate > controlStats.ConversionRate
                        ? bestTreatment.VariantId
                        : controlVariant.VariantId;

                    recommendation = isSignificant
                        ? $"Results are statistically significant. {winningVariant} outperforms with {Math.Abs(liftPercentage):F1}% lift."
                        : "Results are not yet statistically significant. Continue collecting data.";
                }
                else
                {
                    recommendation = $"Insufficient sample size. Need at least {experiment.MinSampleSize} per variant.";
                }
            }

            var totalSampleSize = experiment.Variants.Sum(v => v.TotalAssignments);

            return new StatisticalSignificanceResult
            {
                ExperimentId = experimentId,
                IsSignificant = isSignificant,
                PValue = pValue,
                ConfidenceLevel = 1 - pValue,
                WinningVariant = winningVariant,
                LiftPercentage = liftPercentage,
                TotalSampleSize = totalSampleSize,
                VariantStats = variantStats,
                Recommendation = recommendation
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate significance for experiment {ExperimentId}", experimentId);
            return new StatisticalSignificanceResult
            {
                ExperimentId = experimentId,
                Recommendation = $"Error calculating significance: {ex.Message}"
            };
        }
    }

    public async Task<ExperimentConfiguration?> GetExperimentAsync(string experimentId)
    {
        return await _dbContext.ExperimentConfigurations
            .Include(e => e.Variants)
            .FirstOrDefaultAsync(e => e.ExperimentId == experimentId);
    }

    public async Task<List<ExperimentConfiguration>> GetRunningExperimentsAsync()
    {
        return await _dbContext.ExperimentConfigurations
            .Include(e => e.Variants)
            .Where(e => e.Status == ExperimentStatus.Running)
            .ToListAsync();
    }

    public async Task<ExperimentConfiguration> CreateExperimentAsync(
        string experimentId,
        string name,
        string targetMetric,
        List<CreateVariantRequest> variants,
        string? description = null,
        decimal trafficAllocation = 1.0m,
        int minSampleSize = 100)
    {
        // Normalize traffic weights
        var totalWeight = variants.Sum(v => v.TrafficWeight);
        foreach (var v in variants)
        {
            v.TrafficWeight = v.TrafficWeight / totalWeight;
        }

        var experiment = new ExperimentConfiguration
        {
            ExperimentId = experimentId,
            ExperimentName = name,
            Description = description,
            TargetMetric = targetMetric,
            TrafficAllocation = trafficAllocation,
            MinSampleSize = minSampleSize,
            Status = ExperimentStatus.Draft,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var variantRequest in variants)
        {
            experiment.Variants.Add(new ExperimentVariant
            {
                VariantId = variantRequest.VariantId,
                VariantName = variantRequest.Name,
                TrafficWeight = variantRequest.TrafficWeight,
                IsControl = variantRequest.IsControl,
                StrategyConfiguration = variantRequest.StrategyConfiguration,
                Description = variantRequest.Description,
                CreatedAt = DateTime.UtcNow
            });
        }

        _dbContext.ExperimentConfigurations.Add(experiment);
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation(
            "Created experiment {ExperimentId} with {VariantCount} variants",
            experimentId, variants.Count);

        return experiment;
    }

    public async Task<bool> StartExperimentAsync(string experimentId)
    {
        var experiment = await _dbContext.ExperimentConfigurations
            .FirstOrDefaultAsync(e => e.ExperimentId == experimentId);

        if (experiment == null || experiment.Status != ExperimentStatus.Draft)
        {
            return false;
        }

        experiment.Status = ExperimentStatus.Running;
        experiment.StartDate = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Started experiment {ExperimentId}", experimentId);
        return true;
    }

    public async Task<bool> StopExperimentAsync(string experimentId)
    {
        var experiment = await _dbContext.ExperimentConfigurations
            .FirstOrDefaultAsync(e => e.ExperimentId == experimentId);

        if (experiment == null || experiment.Status != ExperimentStatus.Running)
        {
            return false;
        }

        experiment.Status = ExperimentStatus.Completed;
        experiment.EndDate = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync();

        _logger.LogInformation("Stopped experiment {ExperimentId}", experimentId);
        return true;
    }

    public async Task<bool> IsUserInExperimentAsync(int userId, string experimentId)
    {
        return await _dbContext.ExperimentAssignments
            .AnyAsync(a =>
                a.Experiment!.ExperimentId == experimentId &&
                a.UserId == userId &&
                a.IsActive);
    }

    public async Task<RecommendationStrategyConfig> GetRecommendationStrategyConfigAsync(int userId)
    {
        try
        {
            // Look for active recommendation experiments
            var runningExperiments = await _dbContext.ExperimentConfigurations
                .Include(e => e.Variants)
                .Where(e => e.Status == ExperimentStatus.Running &&
                           e.ExperimentId.StartsWith(RecommendationExperimentPrefix))
                .ToListAsync();

            foreach (var experiment in runningExperiments)
            {
                var variant = await GetVariantForUserAsync(userId, experiment.ExperimentId);
                if (variant != null)
                {
                    var config = new RecommendationStrategyConfig
                    {
                        ExperimentId = experiment.ExperimentId,
                        VariantId = variant.VariantId
                    };

                    if (!string.IsNullOrEmpty(variant.StrategyConfiguration))
                    {
                        try
                        {
                            var strategyConfig = JsonSerializer.Deserialize<Dictionary<string, object>>(
                                variant.StrategyConfiguration);

                            if (strategyConfig != null)
                            {
                                config.Strategy = strategyConfig.GetValueOrDefault("strategy")?.ToString() ?? "default";

                                if (strategyConfig.TryGetValue("collaborative_weight", out var cw))
                                    config.CollaborativeWeight = Convert.ToDecimal(cw.ToString());

                                if (strategyConfig.TryGetValue("content_based_weight", out var cbw))
                                    config.ContentBasedWeight = Convert.ToDecimal(cbw.ToString());

                                if (strategyConfig.TryGetValue("market_based_weight", out var mbw))
                                    config.MarketBasedWeight = Convert.ToDecimal(mbw.ToString());

                                if (strategyConfig.TryGetValue("use_personalization", out var up))
                                    config.UsePersonalization = Convert.ToBoolean(up.ToString());

                                config.AdditionalConfig = strategyConfig;
                            }
                        }
                        catch (JsonException)
                        {
                        // Ignore JSON parse errors, use defaults
                        }
                    }

                    return config;
                }
            }

            return new RecommendationStrategyConfig { Strategy = "default" };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get recommendation strategy config for user {UserId}", userId);
            return new RecommendationStrategyConfig { Strategy = "default" };
        }
    }

    private bool ShouldIncludeUser(int userId, string experimentId, decimal trafficAllocation)
    {
        // Use deterministic hashing for consistent assignment
        var hash = ComputeAssignmentHash(userId, experimentId + TrafficAllocationHashSuffix);
        var hashValue = Convert.ToUInt32(hash[..HashHexPrefixLength], 16) / (double)uint.MaxValue;
        return hashValue <= (double)trafficAllocation;
    }

    private ExperimentVariant? AssignToVariant(int userId, ExperimentConfiguration experiment)
    {
        if (experiment.Variants.Count == 0)
        {
            return null;
        }

        // Deterministic assignment using hash
        var hash = ComputeAssignmentHash(userId, experiment.ExperimentId);
        var hashValue = Convert.ToUInt32(hash[..HashHexPrefixLength], 16) / (double)uint.MaxValue;

        // Select variant based on cumulative weight
        double cumulativeWeight = 0;
        foreach (var variant in experiment.Variants.OrderBy(v => v.VariantId))
        {
            cumulativeWeight += (double)variant.TrafficWeight;
            if (hashValue <= cumulativeWeight)
            {
                return variant;
            }
        }

        // Fallback to first variant
        return experiment.Variants.First();
    }

    private static string ComputeAssignmentHash(int userId, string experimentId)
    {
        return CryptoUtility.ComputeSha256($"{userId}:{experimentId}").ToUpperInvariant();
    }

    private static VariantStatistics CalculateVariantStatistics(ExperimentVariant variant)
    {
        var sampleSize = variant.TotalAssignments;
        var conversions = variant.TotalConversions;
        var conversionRate = sampleSize > 0 ? (decimal)conversions / sampleSize : 0;

        var standardError = sampleSize > 0
            ? (decimal)Math.Sqrt((double)conversionRate * (1 - (double)conversionRate) / sampleSize)
            : 0;

        // 95% confidence interval (z = 1.96)
        var marginOfError = ConfidenceIntervalZScore95 * standardError;

        return new VariantStatistics
        {
            VariantId = variant.VariantId,
            SampleSize = sampleSize,
            Conversions = conversions,
            ConversionRate = conversionRate,
            StandardError = standardError,
            ConfidenceIntervalLow = Math.Max(0, conversionRate - marginOfError),
            ConfidenceIntervalHigh = Math.Min(1, conversionRate + marginOfError)
        };
    }

    private static (double zScore, decimal pValue) CalculateZTestForProportions(
        decimal p1, int n1,
        decimal p2, int n2)
    {
        // Pooled proportion
        var pooled = ((double)p1 * n1 + (double)p2 * n2) / (n1 + n2);

        // Standard error of difference
        var se = Math.Sqrt(pooled * (1 - pooled) * (1.0 / n1 + 1.0 / n2));

        if (se == 0)
        {
            return (0, 1.0m);
        }

        // Z-score
        var zScore = ((double)p2 - (double)p1) / se;

        // Two-tailed p-value (using normal approximation)
        var pValue = 2 * (1 - NormalCdf(Math.Abs(zScore)));

        return (zScore, (decimal)pValue);
    }

    private static double NormalCdf(double x)
    {
        // Approximation of the standard normal CDF
        const double a1 = 0.254829592;
        const double a2 = -0.284496736;
        const double a3 = 1.421413741;
        const double a4 = -1.453152027;
        const double a5 = 1.061405429;
        const double p = 0.3275911;

        var sign = x < 0 ? -1 : 1;
        x = Math.Abs(x) / Math.Sqrt(2);

        var t = 1.0 / (1.0 + p * x);
        var y = 1.0 - (((((a5 * t + a4) * t) + a3) * t + a2) * t + a1) * t * Math.Exp(-x * x);

        return 0.5 * (1.0 + sign * y);
    }
}
