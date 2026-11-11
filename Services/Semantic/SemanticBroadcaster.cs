using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Hubs;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Multi-hub SignalR broadcaster for semantic events sourced from the
/// `scraper:semantic` Redis Stream.
///
/// This class is the sole place where semantic-event → hub fan-out
/// occurs. Every broadcast method is idempotent with respect to the
/// SignalR infrastructure (duplicate calls are tolerated) but the
/// upstream <see cref="Services.Scrapers.IScraperIdempotencyService"/>
/// already deduplicates by message id, so duplicate fan-out is rare.
/// </summary>
public sealed class SemanticBroadcaster : ISemanticBroadcaster
{
    // Dedupe window for "rule deactivated" broadcasts. The optimizer may run
    // back-to-back passes that re-evaluate already-deactivated rules; without
    // this, listeners would see the same deactivation event twice in a row.
    // Static + concurrent because this broadcaster is scoped — the dictionary
    // outlives any single DI scope and is shared across hub-context instances.
    private static readonly ConcurrentDictionary<int, DateTime> LastBroadcastDeactivatedAt = new();
    private static readonly TimeSpan DeactivationBroadcastDedupeWindow = TimeSpan.FromMinutes(5);

    private readonly IHubContext<SemanticIntelligenceHub> _semantic;
    private readonly IHubContext<RecommendationHub> _recommendation;
    private readonly IHubContext<ScraperHub> _scraper;
    private readonly ILogger<SemanticBroadcaster> _logger;

    public SemanticBroadcaster(
        IHubContext<SemanticIntelligenceHub> semantic,
        IHubContext<RecommendationHub> recommendation,
        IHubContext<ScraperHub> scraper,
        ILogger<SemanticBroadcaster> logger)
    {
        _semantic = semantic;
        _recommendation = recommendation;
        _scraper = scraper;
        _logger = logger;
    }

    public async Task BroadcastAnalysisProgressAsync(AnalysisProgressPayload payload, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group($"Analysis_{payload.AnalysisId}")
            .SendAsync(SignalRMethods.SemanticIntelligence.AnalysisProgressUpdate, payload, ct);
        _logger.LogDebug("Broadcast analysis progress for {AnalysisId} ({Stage} {Percent}%)",
            payload.AnalysisId, payload.Stage, payload.Percent);
    }

    public async Task BroadcastAnalysisCompleteAsync(AnalysisCompletePayload payload, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group($"Analysis_{payload.AnalysisId}")
            .SendAsync(SignalRMethods.SemanticIntelligence.AnalysisCompleted, payload, ct);
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.AnalysisFinished, payload, ct);
        _logger.LogInformation("Broadcast analysis complete for {AnalysisId} success={Success}",
            payload.AnalysisId, payload.Success);
    }

    public async Task BroadcastMarketUpdateAsync(MarketUpdatePayload payload, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.MarketIntelligenceUpdate, payload, ct);
        await _scraper.Clients.All
            .SendAsync(SignalRMethods.Scraper.MarketIntelligenceGenerated, payload, ct);
        _logger.LogDebug("Broadcast market update {UpdateType}", payload.UpdateType);
    }

    public async Task BroadcastRecommendationGeneratedAsync(RecommendationGeneratedPayload payload, CancellationToken ct = default)
    {
        await _recommendation.Clients
            .Group($"User_{payload.UserId}")
            .SendAsync(SignalRMethods.Recommendation.NewRecommendationsAvailable, payload, ct);
        _logger.LogDebug("Broadcast recommendation generated user={UserId} count={Count}",
            payload.UserId, payload.RecommendationCount);
    }

    public async Task BroadcastLearningEventAsync(LearningEventPayload payload, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.AdaptiveLearningEvent, payload, ct);
        _logger.LogDebug("Broadcast learning event {EventType} domain={Domain}",
            payload.EventType, payload.Domain);
    }

    public async Task BroadcastQualityPredictionAsync(QualityPredictionPayload payload, CancellationToken ct = default)
    {
        await _scraper.Clients.All
            .SendAsync(SignalRMethods.Scraper.QualityPrediction, payload, ct);
        _logger.LogDebug("Broadcast quality prediction url={Url} score={Score}",
            payload.Url, payload.QualityScore);
    }

    // ── Adaptive learning closed-loop broadcasts ────────────────────────

    public async Task BroadcastLearningRuleCreatedAsync(object ruleDto, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningRuleCreated, ruleDto, ct);
        _logger.LogDebug("Broadcast LearningRuleCreated");
    }

    public async Task BroadcastLearningRuleUpdatedAsync(object ruleDto, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningRuleUpdated, ruleDto, ct);
        _logger.LogDebug("Broadcast LearningRuleUpdated");
    }

    public async Task BroadcastLearningRuleDeactivatedAsync(int ruleId, string reason, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        if (LastBroadcastDeactivatedAt.TryGetValue(ruleId, out var prior)
            && now - prior < DeactivationBroadcastDedupeWindow)
        {
            _logger.LogDebug(
                "Suppressed duplicate LearningRuleDeactivated rule={RuleId} (broadcast {Elapsed}s ago)",
                ruleId, (now - prior).TotalSeconds);
            return;
        }

        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningRuleDeactivated,
                new { ruleId, reason, deactivatedAt = now }, ct);

        LastBroadcastDeactivatedAt[ruleId] = now;
        _logger.LogDebug("Broadcast LearningRuleDeactivated rule={RuleId} reason={Reason}", ruleId, reason);
    }

    public async Task BroadcastLearningRuleAppliedAsync(int ruleId, string outcome, int? scraperRunId, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningRuleApplied,
                new { ruleId, outcome, scraperRunId, appliedAt = DateTime.UtcNow }, ct);
    }

    public async Task BroadcastOptimizationStartedAsync(int scraperId, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningOptimizationStarted,
                new { scraperId, startedAt = DateTime.UtcNow }, ct);
        _logger.LogInformation("Broadcast LearningOptimizationStarted scraper={ScraperId}", scraperId);
    }

    public async Task BroadcastOptimizationProgressAsync(int scraperId, double percent, string? stage, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningOptimizationProgress,
                new { scraperId, percent, stage, at = DateTime.UtcNow }, ct);
    }

    public async Task BroadcastOptimizationFinishedAsync(int scraperId, object summary, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningOptimizationFinished,
                new { scraperId, summary, finishedAt = DateTime.UtcNow }, ct);
        _logger.LogInformation("Broadcast LearningOptimizationFinished scraper={ScraperId}", scraperId);
    }

    public async Task BroadcastLearningConfigurationChangedAsync(object configDto, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.SemanticIntelligence.LearningConfigurationChanged, configDto, ct);
        _logger.LogDebug("Broadcast LearningConfigurationChanged");
    }

    public async Task BroadcastRecommendationsChangedAsync(string reason, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(
                SignalRMethods.SemanticIntelligence.LearningRecommendationsRefreshed,
                new { reason, at = DateTime.UtcNow },
                ct);
        _logger.LogDebug("Broadcast LearningRecommendationsRefreshed reason={Reason}", reason);
    }

    public async Task BroadcastInsightsChangedAsync(string reason, CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group("SemanticIntelligence")
            .SendAsync(
                SignalRMethods.SemanticIntelligence.LearningInsightsRefreshed,
                new { reason, at = DateTime.UtcNow },
                ct);
        _logger.LogDebug("Broadcast LearningInsightsRefreshed reason={Reason}", reason);
    }

    // ─── Cluster admin broadcasts ─────────────────────────────────────

    public async Task BroadcastClusteringStartedAsync(
        string analysisId,
        string algorithm,
        string? triggeredByUserId,
        CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group(SignalRMethods.SemanticIntelligence.ClusterAdminGroup)
            .SendAsync(SignalRMethods.SemanticIntelligence.ClusteringStarted,
                new { analysisId, algorithm, triggeredByUserId, startedAt = DateTime.UtcNow }, ct);
        _logger.LogInformation("Broadcast ClusteringStarted analysis={AnalysisId} algorithm={Algorithm}",
            analysisId, algorithm);
    }

    public async Task BroadcastClusteringProgressAsync(
        string analysisId,
        double percent,
        string stage,
        string? message,
        CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group(SignalRMethods.SemanticIntelligence.ClusterAdminGroup)
            .SendAsync(SignalRMethods.SemanticIntelligence.ClusteringProgress,
                new { analysisId, percent, stage, message, at = DateTime.UtcNow }, ct);
    }

    public async Task BroadcastClusteringFinishedAsync(
        string analysisId,
        int clusterCount,
        decimal? averageSilhouette,
        long durationMs,
        CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group(SignalRMethods.SemanticIntelligence.ClusterAdminGroup)
            .SendAsync(SignalRMethods.SemanticIntelligence.ClusteringFinished,
                new { analysisId, clusterCount, averageSilhouette, durationMs, finishedAt = DateTime.UtcNow }, ct);
        _logger.LogInformation(
            "Broadcast ClusteringFinished analysis={AnalysisId} clusters={Count} silhouette={Silhouette} duration={Duration}ms",
            analysisId, clusterCount, averageSilhouette, durationMs);
    }

    public async Task BroadcastClusterChangedAsync(
        string clusterKey,
        string changeType,
        string actorUserId,
        CancellationToken ct = default)
    {
        await _semantic.Clients
            .Group(SignalRMethods.SemanticIntelligence.ClusterAdminGroup)
            .SendAsync(SignalRMethods.SemanticIntelligence.ClusterChanged,
                new { clusterKey, changeType, actorUserId, at = DateTime.UtcNow }, ct);
    }

    // ─── Per-user recommendation/interaction broadcasts ───────────────────

    public async Task BroadcastUserRecommendationsRefreshAsync(string aspNetUserId, int count, string message, CancellationToken ct = default)
    {
        await _recommendation.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Recommendation.NewRecommendationsAvailable,
                new { count, message, timestamp = DateTime.UtcNow }, ct);
    }

    public async Task BroadcastUserRecommendationUpdateAsync(string aspNetUserId, object payload, CancellationToken ct = default)
    {
        await _scraper.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Scraper.RecommendationUpdate, payload, ct);
    }

    public async Task BroadcastUserInteractionTrackedAsync(string aspNetUserId, object payload, CancellationToken ct = default)
    {
        await _recommendation.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Recommendation.InteractionTracked, payload, ct);
    }

    public async Task BroadcastUserRecommendationsUpdatedAsync(string aspNetUserId, object payload, CancellationToken ct = default)
    {
        await _recommendation.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Recommendation.RecommendationsUpdated, payload, ct);
    }

    public async Task BroadcastUserRecommendationScoreUpdateAsync(string aspNetUserId, object payload, CancellationToken ct = default)
    {
        await _recommendation.Clients
            .Group($"User_{aspNetUserId}")
            .SendAsync(SignalRMethods.Recommendation.RecommendationScoreUpdate, payload, ct);
    }

    public async Task BroadcastRejectionRecordedAsync(string aspNetUserId, int boatListingId, string? rejectionCategory, CancellationToken ct = default)
    {
        await _scraper.Clients
            .Group("SemanticIntelligence")
            .SendAsync(SignalRMethods.Scraper.RejectionRecorded,
                new { UserId = aspNetUserId, BoatListingId = boatListingId, RejectionCategory = rejectionCategory, Timestamp = DateTime.UtcNow }, ct);
    }
}
