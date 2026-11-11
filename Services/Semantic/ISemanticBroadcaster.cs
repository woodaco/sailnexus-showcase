using SailNexus.DTOs.Scrapers.Streams;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Fan-out of semantic-subsystem events from Redis Streams to the
/// SignalR hubs.
///
/// Called from <see cref="Services.Scrapers.ScraperStreamConsumerService"/>
/// when a `scraper:semantic` envelope arrives.
/// </summary>
public interface ISemanticBroadcaster
{
    Task BroadcastAnalysisProgressAsync(AnalysisProgressPayload payload, CancellationToken ct = default);
    Task BroadcastAnalysisCompleteAsync(AnalysisCompletePayload payload, CancellationToken ct = default);
    Task BroadcastMarketUpdateAsync(MarketUpdatePayload payload, CancellationToken ct = default);
    Task BroadcastRecommendationGeneratedAsync(RecommendationGeneratedPayload payload, CancellationToken ct = default);
    Task BroadcastLearningEventAsync(LearningEventPayload payload, CancellationToken ct = default);
    Task BroadcastQualityPredictionAsync(QualityPredictionPayload payload, CancellationToken ct = default);

    // Adaptive learning closed-loop signals
    Task BroadcastLearningRuleCreatedAsync(object ruleDto, CancellationToken ct = default);
    Task BroadcastLearningRuleUpdatedAsync(object ruleDto, CancellationToken ct = default);
    Task BroadcastLearningRuleDeactivatedAsync(int ruleId, string reason, CancellationToken ct = default);
    Task BroadcastLearningRuleAppliedAsync(int ruleId, string outcome, int? scraperRunId, CancellationToken ct = default);
    Task BroadcastOptimizationStartedAsync(int scraperId, CancellationToken ct = default);
    Task BroadcastOptimizationProgressAsync(int scraperId, double percent, string? stage, CancellationToken ct = default);
    Task BroadcastOptimizationFinishedAsync(int scraperId, object summary, CancellationToken ct = default);
    Task BroadcastLearningConfigurationChangedAsync(object configDto, CancellationToken ct = default);

    /// <summary>
    /// Fired when the underlying data that drives the Recommendations tab
    /// has changed (rule deactivated, optimizer run, config flipped,
    /// accept/dismiss recorded). Frontend debounces + re-fetches.
    /// </summary>
    Task BroadcastRecommendationsChangedAsync(string reason, CancellationToken ct = default);

    /// <summary>Analogous to Recommendations — fired when insight inputs change.</summary>
    Task BroadcastInsightsChangedAsync(string reason, CancellationToken ct = default);

    // Cluster admin lifecycle broadcasts. All broadcast to the
    // SignalRMethods.SemanticIntelligence.ClusterAdminGroup so the cluster
    // admin store patches state without polling.
    Task BroadcastClusteringStartedAsync(string analysisId, string algorithm, string? triggeredByUserId, CancellationToken ct = default);
    Task BroadcastClusteringProgressAsync(string analysisId, double percent, string stage, string? message, CancellationToken ct = default);
    Task BroadcastClusteringFinishedAsync(string analysisId, int clusterCount, decimal? averageSilhouette, long durationMs, CancellationToken ct = default);
    Task BroadcastClusterChangedAsync(string clusterKey, string changeType, string actorUserId, CancellationToken ct = default);

    // Per-user recommendation/interaction broadcasts. These are sourced
    // from user actions (HTTP POST → DB write) but still funnel through
    // the broadcaster so the hub plumbing lives in one place.
    Task BroadcastUserRecommendationsRefreshAsync(string aspNetUserId, int count, string message, CancellationToken ct = default);
    Task BroadcastUserRecommendationUpdateAsync(string aspNetUserId, object payload, CancellationToken ct = default);
    Task BroadcastUserInteractionTrackedAsync(string aspNetUserId, object payload, CancellationToken ct = default);
    Task BroadcastUserRecommendationsUpdatedAsync(string aspNetUserId, object payload, CancellationToken ct = default);
    Task BroadcastUserRecommendationScoreUpdateAsync(string aspNetUserId, object payload, CancellationToken ct = default);
    Task BroadcastRejectionRecordedAsync(string aspNetUserId, int boatListingId, string? rejectionCategory, CancellationToken ct = default);
}
