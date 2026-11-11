using SailNexus.DTOs.Notifications;
using SailNexus.Models.Scrapers;

namespace SailNexus.Engines.Abstract;

/// <summary>
/// Pure business logic engine for evaluating scraper alert conditions.
/// Following IDesign methodology: Engines contain NO I/O operations.
/// All data is passed in as parameters from the Manager layer.
/// Not to be confused with ISemanticAlertEngine which handles user-facing smart alerts.
/// </summary>
public interface IScraperAlertsEngine
{
    /// <summary>
    /// Evaluates failure rate alert condition based on scraper run statistics.
    /// </summary>
    AlertTestResultDto EvaluateFailureRateCondition(ScraperAlert alert, int successfulRuns, int failedRuns);

    /// <summary>
    /// Evaluates no-data-found alert condition based on recent scraper runs.
    /// </summary>
    AlertTestResultDto EvaluateNoDataFoundCondition(ScraperAlert alert, List<ScraperRun> recentRuns);

    /// <summary>
    /// Evaluates runtime exceeded alert condition based on the last scraper run.
    /// </summary>
    AlertTestResultDto EvaluateRuntimeExceededCondition(ScraperAlert alert, ScraperRun? lastRun);

    /// <summary>
    /// Evaluates error threshold alert condition based on recent error count.
    /// </summary>
    AlertTestResultDto EvaluateErrorThresholdCondition(ScraperAlert alert, int recentErrorCount);
}
