using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for managing adaptive learning rules
/// </summary>
public interface IAdaptiveLearningRuleRepository : IGenericRepository<AdaptiveLearningRule>
{
    /// <summary>
    /// Get learning rules by learning result ID
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetByLearningResultAsync(int learningResultId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning rules by scraper ID
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetByScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get active learning rules for a scraper
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetActiveRulesForScraperAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning rules by rule type
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetByRuleTypeAsync(string ruleType, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning rules by confidence score range
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning rules by performance score range
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetByPerformanceScoreRangeAsync(decimal minPerformance, decimal maxPerformance, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get top performing learning rules
    /// </summary>
    Task<List<AdaptiveLearningRule>> GetTopPerformingRulesAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Evaluate learning rule performance
    /// </summary>
    Task<Dictionary<string, object>> EvaluateRulePerformanceAsync(int ruleId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Optimize learning rules for a scraper
    /// </summary>
    Task<bool> OptimizeRulesAsync(int scraperId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get learning rule statistics
    /// </summary>
    Task<Dictionary<string, object>> GetRuleStatisticsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Search learning rules
    /// </summary>
    Task<List<AdaptiveLearningRule>> SearchAsync(
        string? searchTerm = null,
        List<int>? scraperIds = null,
        List<string>? ruleTypes = null,
        bool? isActive = null,
        decimal? minConfidence = null,
        decimal? minPerformanceScore = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get rule effectiveness by type
    /// </summary>
    Task<Dictionary<string, decimal>> GetRuleEffectivenessByTypeAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Deactivate underperforming rules
    /// </summary>
    Task<int> DeactivateUnderperformingRulesAsync(decimal minPerformanceThreshold, CancellationToken cancellationToken = default);

    /// <summary>
    /// Delete obsolete rules that are no longer effective
    /// </summary>
    Task<int> DeleteObsoleteRulesAsync(int retentionDays, decimal minEffectiveness, CancellationToken cancellationToken = default);

    /// <summary>
    /// Aggregate per-rule performance from the <c>AdaptiveLearningRuleApplications</c>
    /// table (the canonical source of rule application data). Optionally
    /// filtered by scraper and time window. Returns one row per rule that
    /// has at least one application in the window (or is active, when
    /// <paramref name="includeRulesWithNoApplications"/> is true).
    /// </summary>
    Task<List<RulePerformanceAggregate>> GetPerformanceFromApplicationsAsync(
        int? scraperId,
        DateTime? from,
        DateTime? to,
        bool includeRulesWithNoApplications = true,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Aggregate computed from <c>AdaptiveLearningRuleApplications</c> rows for a
/// single rule in a time window. Shaped to map 1:1 onto the admin
/// <c>RulePerformanceDto</c> while staying transport-agnostic.
/// </summary>
public sealed record RulePerformanceAggregate(
    int RuleId,
    string RuleName,
    string RuleType,
    string? RuleCategory,
    int ScraperId,
    bool IsActive,
    int ApplicationCount,
    int SuccessCount,
    decimal SuccessRate,
    decimal AverageImpact,
    decimal PerformanceScore,
    decimal ConfidenceScore,
    int Priority,
    DateTime LastApplied,
    DateTime? LastAppliedAt,
    DateTime CreatedAt);
