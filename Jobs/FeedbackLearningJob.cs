using System.Text.Json;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scrapers.Streams;
using SailNexus.Infrastructure;
using SailNexus.Services;
using SailNexus.Services.AdaptiveLearning;
using SailNexus.Services.Semantic;

namespace SailNexus.Jobs;

/// <summary>
/// Background job for processing user feedback and sending learning signals to Python service.
/// Handles:
/// - Batch processing of recommendation feedback
/// - Sending interaction data to Python for model improvement
/// - Updating recommendation effectiveness scores based on patterns
/// - Computing aggregate feedback metrics
/// </summary>
public class FeedbackLearningJob
{
    private readonly SailboatNexusContext _dbContext;
    // T-0688: split ISemanticRecommendationClient — job only calls
    // TrackUserInteractionAsync, which now lives on ISemanticUserActivityClient.
    private readonly ISemanticUserActivityClient _semanticUserActivity;
    private readonly IRecommendationPersistenceService _persistenceService;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly ILearningRulePublisher _learningRulePublisher;
    private readonly ILogger<FeedbackLearningJob> _logger;

    public FeedbackLearningJob(
        SailboatNexusContext dbContext,
        ISemanticUserActivityClient semanticUserActivity,
        IRecommendationPersistenceService persistenceService,
        IServiceDiscoveryService serviceDiscovery,
        ILearningRulePublisher learningRulePublisher,
        ILogger<FeedbackLearningJob> logger)
    {
        _dbContext = dbContext;
        _semanticUserActivity = semanticUserActivity;
        _persistenceService = persistenceService;
        _serviceDiscovery = serviceDiscovery;
        _learningRulePublisher = learningRulePublisher;
        _logger = logger;
    }

    /// <summary>
    /// Process pending feedback items and send to Python for learning.
    /// Runs every hour to batch feedback for efficient processing.
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })]
    [Queue("learning")]
    public async Task ProcessPendingFeedbackAsync()
    {
        if (!await WaitForServiceReadyAsync()) return;

        _logger.LogInformation("Starting feedback learning job - processing pending feedback");

        try
        {
            // Get items that need feedback processing (clicked but not yet sent to Python)
            var itemsNeedingProcessing = await _persistenceService.GetItemsNeedingFeedbackAsync(100);

            if (!itemsNeedingProcessing.Any())
            {
                _logger.LogDebug("No pending feedback items to process");
                return;
            }

            _logger.LogInformation("Processing {Count} feedback items", itemsNeedingProcessing.Count);

            var successCount = 0;
            var failCount = 0;

            foreach (var item in itemsNeedingProcessing)
            {
                try
                {
                    // Get the user ID and recommendation type from the parent recommendation result
                    var result = await _dbContext.SemanticRecommendationResults
                        .Where(r => r.RecommendationItems.Any(ri => ri.Id == item.Id))
                        .Select(r => new { r.UserId, r.User, r.RecommendationType, r.RecommendationContext })
                        .FirstOrDefaultAsync();

                    if (result?.User?.AspNetUserId == null)
                    {
                        _logger.LogDebug("Skipping item {ItemId} - no user found", item.Id);
                        continue;
                    }

                    // Calculate time to interaction in milliseconds
                    var timeToInteractionMs = item.LastInteractionAt.HasValue
                        ? (item.LastInteractionAt.Value - item.CreatedAt).TotalMilliseconds
                        : 0;

                    // Prepare enhanced feedback data for Python learning
                    var feedbackData = new Dictionary<string, object>
                    {
                        // Core identifiers
                        ["recommendation_item_id"] = item.Id,
                        ["boat_listing_id"] = item.BoatListingId ?? 0,

                        // Interaction flags
                        ["is_viewed"] = item.IsViewed,
                        ["is_clicked"] = item.IsClicked,
                        ["is_liked"] = item.IsLiked,

                        // Scores and metrics
                        ["user_feedback_score"] = item.UserFeedbackScore ?? 0m,
                        ["relevance_score"] = item.RelevanceScore,
                        ["confidence_score"] = item.ConfidenceScore,
                        ["similarity_score"] = item.SimilarityScore,
                        ["effectiveness_score"] = item.EffectivenessScore,
                        ["investment_score"] = item.InvestmentScore ?? 0m,

                        // Position and engagement
                        ["ranking_position"] = item.RankingPosition,
                        ["interaction_count"] = item.InteractionCount,

                        // Recommendation context
                        ["recommendation_type"] = result.RecommendationType.ToString(),
                        ["recommendation_context"] = result.RecommendationContext ?? "",

                        // Timing data (critical for learning)
                        ["time_to_interaction_ms"] = timeToInteractionMs,
                        ["created_at"] = item.CreatedAt.ToString("o"),
                        ["last_interaction_at"] = item.LastInteractionAt?.ToString("o") ?? ""
                    };

                    // Determine interaction type for learning
                    var interactionType = DetermineInteractionType(item);

                    // Send to Python for model learning
                    await _semanticUserActivity.TrackUserInteractionAsync(
                        result.User.AspNetUserId,
                        interactionType,
                        feedbackData);

                    // Mark item as processed so it won't be re-sent on the next run
                    item.FeedbackSentAt = DateTime.UtcNow;

                    successCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to process feedback for item {ItemId}", item.Id);
                    failCount++;
                }
            }

            // Persist the FeedbackSentAt timestamps so processed items are not re-sent
            if (successCount > 0)
            {
                await _dbContext.SaveChangesAsync();
            }

            _logger.LogInformation(
                "Completed feedback processing: {Success} succeeded, {Failed} failed",
                successCount, failCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process pending feedback");
            throw;
        }
    }

    /// <summary>
    /// Update effectiveness scores based on aggregate feedback patterns.
    /// Runs daily to recalculate recommendation quality metrics.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 900 })]
    [Queue("learning")]
    public async Task UpdateEffectivenessScoresAsync()
    {
        _logger.LogInformation("Starting effectiveness score update job");

        try
        {
            // Get all recommendation results from the last 7 days
            var cutoffDate = DateTime.UtcNow.AddDays(-7);

            var recentResults = await _dbContext.SemanticRecommendationResults
                .Include(r => r.RecommendationItems)
                .Where(r => r.CreatedAt >= cutoffDate)
                .Where(r => r.Success)
                .ToListAsync();

            if (!recentResults.Any())
            {
                _logger.LogDebug("No recent recommendation results to process");
                return;
            }

            var updatedCount = 0;

            // Load effectiveness weights from AdaptiveLearningConfiguration
            // once per job run — admins tune these from the Configuration tab
            // (`EffectivenessWeightsJson`). Defaults are the prior hardcoded
            // values so behavior is identical until an admin sets weights.
            var weights = await LoadEffectivenessWeightsAsync();

            foreach (var result in recentResults)
            {
                foreach (var item in result.RecommendationItems)
                {
                    var newEffectiveness = CalculateEffectivenessScore(item, weights);

                    if (Math.Abs(item.EffectivenessScore - newEffectiveness) > 0.01m)
                    {
                        item.EffectivenessScore = newEffectiveness;
                        item.UpdatedAt = DateTime.UtcNow;
                        updatedCount++;
                    }
                }
            }

            if (updatedCount > 0)
            {
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Updated {Count} recommendation item effectiveness scores", updatedCount);
            }
            else
            {
                _logger.LogDebug("No effectiveness scores required updating");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update effectiveness scores");
            throw;
        }
    }

    /// <summary>
    /// Analyze feedback patterns and generate learning insights.
    /// Runs weekly to identify recommendation quality trends.
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    [Queue("learning")]
    public async Task AnalyzeFeedbackPatternsAsync()
    {
        if (!await WaitForServiceReadyAsync()) return;

        _logger.LogInformation("Starting feedback pattern analysis");

        try
        {
            // Get feedback data from the last 30 days
            var cutoffDate = DateTime.UtcNow.AddDays(-30);

            var feedbackData = await _dbContext.SemanticRecommendationItems
                .Where(i => i.CreatedAt >= cutoffDate)
                .Where(i => i.IsClicked || i.UserFeedbackScore.HasValue)
                .GroupBy(i => i.SemanticRecommendationResult!.RecommendationType)
                .Select(g => new
                {
                    RecommendationType = g.Key,
                    TotalItems = g.Count(),
                    ClickedItems = g.Count(i => i.IsClicked),
                    LikedItems = g.Count(i => i.IsLiked),
                    AvgRelevanceScore = g.Average(i => i.RelevanceScore),
                    AvgEffectiveness = g.Average(i => i.EffectivenessScore),
                    PositiveFeedback = g.Count(i => i.UserFeedbackScore > 0),
                    NegativeFeedback = g.Count(i => i.UserFeedbackScore < 0)
                })
                .ToListAsync();

            foreach (var pattern in feedbackData)
            {
                var clickRate = pattern.TotalItems > 0
                    ? (decimal)pattern.ClickedItems / pattern.TotalItems * 100
                    : 0;

                var positiveRate = pattern.PositiveFeedback + pattern.NegativeFeedback > 0
                    ? (decimal)pattern.PositiveFeedback / (pattern.PositiveFeedback + pattern.NegativeFeedback) * 100
                    : 0;

                _logger.LogInformation(
                    "Recommendation Type: {Type} | Click Rate: {ClickRate:F1}% | " +
                    "Positive Rate: {PositiveRate:F1}% | Avg Relevance: {Relevance:F2} | Avg Effectiveness: {Effectiveness:F2}",
                    pattern.RecommendationType,
                    clickRate,
                    positiveRate,
                    pattern.AvgRelevanceScore,
                    pattern.AvgEffectiveness);

                // Send pattern data to Python for model tuning
                try
                {
                    await _semanticUserActivity.TrackUserInteractionAsync(
                        "system",
                        "feedback_pattern_analysis",
                        new Dictionary<string, object>
                        {
                            ["recommendation_type"] = pattern.RecommendationType.ToString(),
                            ["total_items"] = pattern.TotalItems,
                            ["click_rate"] = clickRate,
                            ["positive_rate"] = positiveRate,
                            ["avg_relevance"] = pattern.AvgRelevanceScore,
                            ["avg_effectiveness"] = pattern.AvgEffectiveness,
                            ["analysis_date"] = DateTime.UtcNow.ToString("o")
                        });
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to send pattern data to Python - non-critical");
                }

                // Drift detection — when a recommendation type is performing
                // poorly relative to the population, propose a rule on the
                // adaptive-learning stream so admins see it in the
                // Recommendations tab and the optimizer can act on it.
                await TryProposeRecommendationDriftRuleAsync(
                    pattern.RecommendationType.ToString(),
                    clickRate: clickRate,
                    positiveRate: positiveRate,
                    avgEffectiveness: pattern.AvgEffectiveness,
                    totalItems: pattern.TotalItems);
            }

            _logger.LogInformation("Completed feedback pattern analysis for {Count} recommendation types",
                feedbackData.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to analyze feedback patterns");
            throw;
        }
    }

    /// <summary>
    /// Detect drift on a recommendation type and propose an adaptive
    /// learning rule when click-rate falls below an absolute floor or
    /// when total volume is large enough that systematic
    /// under-performance is statistically meaningful.
    ///
    /// Published with <c>RuleCategory="recommendation"</c> so the
    /// Adaptive Learning UI can filter recommendation-side rules from
    /// scraper-side rules.
    /// </summary>
    private async Task TryProposeRecommendationDriftRuleAsync(
        string recommendationType,
        decimal clickRate,
        decimal positiveRate,
        decimal avgEffectiveness,
        int totalItems)
    {
        // Don't speak when we don't know — require a meaningful sample.
        if (totalItems < 25) return;

        // Drift triggers — at least one must fire.
        const decimal lowClickRateThresholdPct = 2.0m;          // <2% click rate over the window
        const decimal lowPositiveRateThresholdPct = 30.0m;      // <30% positive when feedback exists
        const decimal lowEffectivenessThreshold = 0.4m;         // <0.4 average effectiveness

        var triggered =
            clickRate < lowClickRateThresholdPct ||
            (positiveRate > 0m && positiveRate < lowPositiveRateThresholdPct) ||
            avgEffectiveness < lowEffectivenessThreshold;

        if (!triggered) return;

        var triggerReasons = new List<string>();
        if (clickRate < lowClickRateThresholdPct)
            triggerReasons.Add($"click_rate {clickRate:F1}% < {lowClickRateThresholdPct:F1}%");
        if (positiveRate > 0m && positiveRate < lowPositiveRateThresholdPct)
            triggerReasons.Add($"positive_rate {positiveRate:F1}% < {lowPositiveRateThresholdPct:F1}%");
        if (avgEffectiveness < lowEffectivenessThreshold)
            triggerReasons.Add($"effectiveness {avgEffectiveness:F2} < {lowEffectivenessThreshold:F2}");

        var ruleName = $"recommendation_drift::{recommendationType}";
        var ruleDescription =
            $"{recommendationType} recommendations are underperforming ({string.Join("; ", triggerReasons)}). " +
            "Investigate scoring weights for this recommendation type.";

        // Stable source rule id so .NET upsert logic doesn't create
        // duplicates run-after-run.
        var sourceRuleId = $"feedback:drift:{recommendationType.ToLowerInvariant()}";

        var conditions = JsonSerializer.SerializeToElement(new[]
        {
            new
            {
                conditionType = "metric_threshold",
                field = "click_rate",
                @operator = "lt",
                value = lowClickRateThresholdPct.ToString("F2"),
            },
            new
            {
                conditionType = "metric_threshold",
                field = "avg_effectiveness",
                @operator = "lt",
                value = lowEffectivenessThreshold.ToString("F2"),
            },
        });

        var actions = JsonSerializer.SerializeToElement(new[]
        {
            new
            {
                actionType = "recommend_reweight",
                target = "recommendation_type",
                parameters = new
                {
                    recommendation_type = recommendationType,
                    suggested = "Reduce ranking weight for this recommendation type until click-rate recovers",
                },
            },
        });

        var payload = new LearningRuleProposedPayload
        {
            ScraperId = 0, // 0 = no specific scraper — recommendation rules are system-wide
            Domain = "recommendation_engine",
            FieldName = recommendationType,
            RuleName = ruleName,
            RuleDescription = ruleDescription,
            RuleType = "recommendation_tuning",
            RuleCategory = "recommendation",
            SourceRuleId = sourceRuleId,
            Conditions = conditions,
            Actions = actions,
            Priority = 50,
            ConfidenceScore = 0.7m,
            ImpactScore = totalItems >= 100 ? 0.7m : 0.5m,
        };

        var messageId = await _learningRulePublisher.PublishRuleProposedAsync(payload);
        if (messageId is not null)
        {
            _logger.LogInformation(
                "Published recommendation-drift rule_proposed for {RecType} (msgId={MsgId}, triggers={Triggers}, totalItems={Total})",
                recommendationType, messageId, string.Join(", ", triggerReasons), totalItems);
        }
    }

    /// <summary>
    /// Clean up old processed feedback data to manage database size.
    /// Runs monthly to remove stale feedback records.
    /// </summary>
    [Queue("maintenance")]
    public async Task CleanupOldFeedbackDataAsync()
    {
        _logger.LogInformation("Starting feedback data cleanup");

        try
        {
            // Use the persistence service's cleanup method
            var deletedCount = await _persistenceService.CleanupOldRecommendationsAsync(90);

            _logger.LogInformation("Cleaned up {Count} old recommendation records", deletedCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cleanup old feedback data");
            throw;
        }
    }

    private async Task<bool> WaitForServiceReadyAsync()
    {
        try
        {
            var isReady = await _serviceDiscovery.WaitForServiceReadyAsync("python-llm", TimeSpan.FromMinutes(2));
            if (!isReady)
            {
                _logger.LogWarning("Python LLM service not available, skipping feedback learning job");
                return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            _logger.LogWarning("Python LLM service connection error during startup: {Error}", ex.Message);
            return false;
        }
    }

    private static string DetermineInteractionType(Models.SemanticIntelligence.SemanticRecommendationItem item)
    {
        // Determine the most significant interaction for learning
        if (item.UserFeedbackScore.HasValue)
        {
            return item.UserFeedbackScore > 0
                ? "recommendation_positive_feedback"
                : item.UserFeedbackScore < 0
                    ? "recommendation_negative_feedback"
                    : "recommendation_neutral_feedback";
        }

        if (item.IsLiked)
            return "recommendation_like";

        if (item.IsClicked)
            return "recommendation_click";

        if (item.IsViewed)
            return "recommendation_view";

        return "recommendation_impression";
    }

    internal static decimal CalculateEffectivenessScore(
        Models.SemanticIntelligence.SemanticRecommendationItem item,
        EffectivenessWeights weights)
    {
        var score = item.RelevanceScore * weights.Relevance;

        if (item.IsViewed) score += weights.Viewed;
        if (item.IsClicked) score += weights.Clicked;
        if (item.IsLiked) score += weights.Liked;

        if (item.UserFeedbackScore.HasValue)
        {
            // Feedback ranges from -1 to 1, scaled by the configured weight.
            score += item.UserFeedbackScore.Value * weights.Feedback;
        }

        if (!item.IsClicked && item.RankingPosition <= 3)
        {
            // Top 3 recommendations that weren't clicked are penalized.
            score -= weights.PositionPenalty;
        }

        if (item.InteractionCount > 1)
        {
            // Engagement depth: capped per-interaction bonus.
            score += Math.Min(weights.EngagementBonusCap, item.InteractionCount * weights.EngagementPerInteraction);
        }

        return Math.Max(0m, Math.Min(1m, score));
    }

    /// <summary>
    /// Load effectiveness weights from AdaptiveLearningConfiguration.
    /// Falls through to <see cref="EffectivenessWeights.Defaults"/> when the
    /// admin has not set custom weights or when JSON parsing fails.
    /// </summary>
    internal async Task<EffectivenessWeights> LoadEffectivenessWeightsAsync()
    {
        var row = await _dbContext.AdaptiveLearningConfigurations
            .AsNoTracking()
            .OrderByDescending(c => c.Id)
            .FirstOrDefaultAsync();

        if (row is null || string.IsNullOrWhiteSpace(row.EffectivenessWeightsJson))
            return EffectivenessWeights.Defaults;

        try
        {
            var parsed = System.Text.Json.JsonSerializer.Deserialize<EffectivenessWeights>(
                row.EffectivenessWeightsJson,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return parsed ?? EffectivenessWeights.Defaults;
        }
        catch (System.Text.Json.JsonException ex)
        {
            _logger.LogWarning(ex,
                "Failed to parse EffectivenessWeightsJson; falling back to defaults. Raw: {Raw}",
                row.EffectivenessWeightsJson);
            return EffectivenessWeights.Defaults;
        }
    }
}

/// <summary>
/// Tunable weights for <see cref="FeedbackLearningJob.CalculateEffectivenessScore"/>.
/// Persisted as JSON in <c>AdaptiveLearningConfiguration.EffectivenessWeightsJson</c>.
/// Property names are intentionally snake_case-mapped via JsonPropertyName
/// so admin-written JSON reads naturally.
/// </summary>
public sealed class EffectivenessWeights
{
    [System.Text.Json.Serialization.JsonPropertyName("relevance")]
    public decimal Relevance { get; set; } = 0.3m;

    [System.Text.Json.Serialization.JsonPropertyName("viewed")]
    public decimal Viewed { get; set; } = 0.1m;

    [System.Text.Json.Serialization.JsonPropertyName("clicked")]
    public decimal Clicked { get; set; } = 0.2m;

    [System.Text.Json.Serialization.JsonPropertyName("liked")]
    public decimal Liked { get; set; } = 0.2m;

    [System.Text.Json.Serialization.JsonPropertyName("feedback")]
    public decimal Feedback { get; set; } = 0.2m;

    [System.Text.Json.Serialization.JsonPropertyName("position_penalty")]
    public decimal PositionPenalty { get; set; } = 0.05m;

    [System.Text.Json.Serialization.JsonPropertyName("engagement_per_interaction")]
    public decimal EngagementPerInteraction { get; set; } = 0.02m;

    [System.Text.Json.Serialization.JsonPropertyName("engagement_bonus_cap")]
    public decimal EngagementBonusCap { get; set; } = 0.1m;

    public static EffectivenessWeights Defaults => new();
}
