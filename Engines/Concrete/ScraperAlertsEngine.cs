using SailNexus.DTOs.Notifications;
using SailNexus.Engines.Abstract;
using SailNexus.Models.Scrapers;

namespace SailNexus.Engines.Concrete;

/// <summary>
/// Pure business logic engine for evaluating scraper alert conditions.
/// Following IDesign methodology: Engines contain NO I/O operations.
/// Data is passed in as parameters from the Manager layer.
/// Not to be confused with SemanticAlertEngine which handles user-facing smart alerts.
/// </summary>
public class ScraperAlertsEngine : IScraperAlertsEngine
{
    private const double PercentMultiplier = 100.0;
    private const int ZeroItemsFound = 0;
    private const int ErrorThresholdWindowHours = 24;

    /// <summary>
    /// Evaluates failure rate alert condition based on scraper run statistics.
    /// Pure business logic - no database access.
    /// </summary>
    public AlertTestResultDto EvaluateFailureRateCondition(ScraperAlert alert, int successfulRuns, int failedRuns)
    {
        var result = CreateBaseResult(alert);

        var totalRuns = successfulRuns + failedRuns;
        if (totalRuns > 0)
        {
            var failureRate = (double)failedRuns / totalRuns * PercentMultiplier;
            result.IsTriggered = failureRate > alert.ThresholdValue;
            result.Message = $"Failure rate: {failureRate:F1}% (threshold: {alert.ThresholdValue}%)";
        }
        else
        {
            result.Message = "No runs available to calculate failure rate";
        }

        return result;
    }

    /// <summary>
    /// Evaluates no-data-found alert condition based on recent scraper runs.
    /// Pure business logic - receives pre-fetched run data from Manager.
    /// </summary>
    public AlertTestResultDto EvaluateNoDataFoundCondition(ScraperAlert alert, List<ScraperRun> recentRuns)
    {
        var result = CreateBaseResult(alert);

        if (recentRuns.Count > 0)
        {
            result.IsTriggered = recentRuns.All(r => r.ItemsFound == ZeroItemsFound);
            result.Message = $"No data found in last {recentRuns.Count} runs";
        }
        else
        {
            result.Message = "No runs available to evaluate";
        }

        return result;
    }

    /// <summary>
    /// Evaluates runtime exceeded alert condition based on the last scraper run.
    /// Pure business logic - receives pre-fetched run data from Manager.
    /// </summary>
    public AlertTestResultDto EvaluateRuntimeExceededCondition(ScraperAlert alert, ScraperRun? lastRun)
    {
        var result = CreateBaseResult(alert);

        if (lastRun?.Duration != null)
        {
            var runtimeMinutes = lastRun.Duration.Value.TotalMinutes;
            result.IsTriggered = runtimeMinutes > alert.ThresholdValue;
            result.Message = $"Runtime: {runtimeMinutes:F1} minutes (threshold: {alert.ThresholdValue} minutes)";
        }
        else
        {
            result.Message = "No run data available to evaluate runtime";
        }

        return result;
    }

    /// <summary>
    /// Evaluates error threshold alert condition based on recent error count.
    /// Pure business logic - receives pre-calculated count from Manager.
    /// </summary>
    public AlertTestResultDto EvaluateErrorThresholdCondition(ScraperAlert alert, int recentErrorCount)
    {
        var result = CreateBaseResult(alert);

        result.IsTriggered = recentErrorCount > alert.ThresholdValue;
        result.Message = $"Errors in last {ErrorThresholdWindowHours}h: {recentErrorCount} (threshold: {alert.ThresholdValue})";

        return result;
    }

    /// <summary>
    /// Creates a base result object for an alert evaluation.
    /// </summary>
    private static AlertTestResultDto CreateBaseResult(ScraperAlert alert)
    {
        return new AlertTestResultDto
        {
            AlertId = alert.Id,
            AlertName = alert.Name,
            IsTriggered = false,
            Message = ""
        };
    }
}
