namespace SailNexus.Services.AdaptiveLearning;

/// <summary>
/// Periodic + on-demand optimizer for adaptive learning rules. Replaces
/// the bug-ridden OptimizeLearningRulesAsync that used to live on
/// SemanticIntelligenceManager.
///
/// All thresholds — performance floor, max-rules-per-scraper, learning
/// rate for priority adjustment — are read from AdaptiveLearningConfiguration
/// at the start of every run. Nothing is hardcoded.
/// </summary>
public interface IAdaptiveLearningOptimizer
{
    /// <summary>
    /// Optimize rules for a single scraper. Pass null to optimize all
    /// scrapers (the Hangfire recurring job uses this path).
    /// </summary>
    Task<AdaptiveLearningOptimizationSummary> OptimizeAsync(
        int? scraperId,
        CancellationToken cancellationToken = default);
}

public sealed record AdaptiveLearningOptimizationSummary
{
    public required int ScrapersProcessed { get; init; }
    public required int RulesEvaluated { get; init; }
    public required int RulesDeactivated { get; init; }
    public required int PrioritiesAdjusted { get; init; }
    public required int RulesPrunedByCap { get; init; }
    public required int ChangesMade { get; init; }
    public required DateTime StartedAt { get; init; }
    public required DateTime FinishedAt { get; init; }
    public List<string> Notes { get; init; } = new();
}
