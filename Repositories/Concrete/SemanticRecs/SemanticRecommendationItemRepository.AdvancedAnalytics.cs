using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class SemanticRecommendationItemRepository
{

    public async Task<RecommendationAnalytics> GetAdvancedAnalyticsAsync(
        int? recommendationResultId = null,
        DateTime? createdAfter = null,
        DateTime? createdBefore = null,
        decimal? minConfidence = null,
        decimal? minEffectiveness = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Generating advanced recommendation analytics");

            var query = _context.SemanticRecommendationItems.AsNoTracking();

            // Apply filters
            if (recommendationResultId.HasValue)
            {
                query = query.Where(sri => sri.SemanticRecommendationResultId == recommendationResultId.Value);
            }

            if (createdAfter.HasValue)
            {
                query = query.Where(sri => sri.CreatedAt >= createdAfter.Value);
            }

            if (createdBefore.HasValue)
            {
                query = query.Where(sri => sri.CreatedAt <= createdBefore.Value);
            }

            if (minConfidence.HasValue)
            {
                query = query.Where(sri => sri.ConfidenceScore >= minConfidence.Value);
            }

            if (minEffectiveness.HasValue)
            {
                query = query.Where(sri => sri.EffectivenessScore >= minEffectiveness.Value);
            }

            var items = await query.ToListAsync(cancellationToken);

            var analytics = new RecommendationAnalytics
            {
                TotalItems = items.Count,
                AverageConfidence = items.Any() ? Math.Round(items.Average(i => i.ConfidenceScore), 4) : 0,
                AverageEffectiveness = items.Any() ?
                    Math.Round(items.Average(i => i.EffectivenessScore), 4) : 0,
                TotalInteractions = items.Sum(i => i.InteractionCount),
                ItemsWithFeedback = items.Count(i => !string.IsNullOrEmpty(i.FeedbackMetadata)),
                MostActiveItem = items.MaxBy(i => i.InteractionCount),
                ConfidenceDistribution = new Dictionary<string, int>
                {
                    ["high"] = items.Count(i => i.ConfidenceScore >= 0.8m),
                    ["medium"] = items.Count(i => i.ConfidenceScore >= 0.6m && i.ConfidenceScore < 0.8m),
                    ["low"] = items.Count(i => i.ConfidenceScore < 0.6m)
                },
                InteractionTrends = CalculateInteractionTrends(items),
                TopReasons = ExtractTopReasons(items)
            };

            _logger.LogDebug("Generated analytics for {TotalItems} recommendation items", analytics.TotalItems);

            return analytics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating advanced recommendation analytics");
            throw;
        }
    }

    // Private helper methods

    private void UpdateEffectivenessScore(SemanticRecommendationItem item, string interactionType)
    {
        var currentScore = item.EffectivenessScore; // Default neutral score

        // Update effectiveness based on interaction type
        var scoreAdjustment = interactionType.ToLower() switch
        {
            "click" => 0.1m,
            "view" => 0.05m,
            "favorite" => 0.2m,
            "contact" => 0.3m,
            "share" => 0.15m,
            "dismiss" => -0.1m,
            "report" => -0.3m,
            _ => 0m
        };

        // Apply weighted average to prevent wild swings
        var weight = 0.3m; // 30% weight for new interaction
        item.EffectivenessScore = Math.Max(0m, Math.Min(1m,
            (currentScore * (1 - weight)) + ((currentScore + scoreAdjustment) * weight)));
    }

    private void UpdateEffectivenessScoreFromFeedback(SemanticRecommendationItem item, string feedbackType)
    {
        var currentScore = item.EffectivenessScore;

        var scoreAdjustment = feedbackType.ToLower() switch
        {
            "helpful" => 0.2m,
            "very_helpful" => 0.3m,
            "not_helpful" => -0.2m,
            "irrelevant" => -0.3m,
            "spam" => -0.5m,
            _ => 0m
        };

        // Apply weighted average with higher weight for explicit feedback
        var weight = 0.5m; // 50% weight for feedback
        item.EffectivenessScore = Math.Max(0m, Math.Min(1m,
            (currentScore * (1 - weight)) + ((currentScore + scoreAdjustment) * weight)));
    }

    private string GetRecommendationType(SemanticRecommendationItem item)
    {
        // Try to extract type from reasons JSON
        if (!string.IsNullOrEmpty(item.Reasons))
        {
            try
            {
                var reasons = JsonSerializer.Deserialize<string[]>(item.Reasons);
                if (reasons?.Any() == true)
                {
                    return reasons.First().ToLower().Replace(" ", "_");
                }
            }
            catch (JsonException)
            {
                // Fall through to confidence-based classification
            }
        }

        // Fallback to confidence-based classification
        return item.ConfidenceScore switch
        {
            >= 0.8m => "high_confidence",
            >= 0.6m => "medium_confidence",
            _ => "low_confidence"
        };
    }

    private decimal CalculateStandardDeviation(List<decimal> values)
    {
        if (!values.Any()) return 0m;

        var average = values.Average();
        var variance = values.Average(v => (decimal)Math.Pow((double)(v - average), 2));
        return (decimal)Math.Sqrt((double)variance);
    }

    private Dictionary<string, object> CalculateInteractionTrends(List<SemanticRecommendationItem> items)
    {
        var itemsWithInteractions = items.Where(i => i.LastInteractionAt.HasValue).ToList();

        if (!itemsWithInteractions.Any())
        {
            return new Dictionary<string, object> { ["no_data"] = true };
        }

        var last30Days = DateTime.UtcNow.AddDays(-30);
        var recentInteractions = itemsWithInteractions.Count(i => i.LastInteractionAt >= last30Days);

        return new Dictionary<string, object>
        {
            ["recent_interactions_30d"] = recentInteractions,
            ["interaction_rate"] = itemsWithInteractions.Count > 0 ?
                Math.Round((decimal)recentInteractions / itemsWithInteractions.Count * 100, 2) : 0,
            ["avg_time_to_interaction"] = CalculateAverageTimeToInteraction(itemsWithInteractions)
        };
    }

    private decimal CalculateAverageTimeToInteraction(List<SemanticRecommendationItem> items)
    {
        var timeDifferences = items
            .Where(i => i.LastInteractionAt.HasValue)
            .Select(i => (i.LastInteractionAt!.Value - i.CreatedAt).TotalHours)
            .Where(hours => hours >= 0)
            .ToList();

        return timeDifferences.Any() ? (decimal)timeDifferences.Average() : 0m;
    }

    private List<string> ExtractTopReasons(List<SemanticRecommendationItem> items)
    {
        var allReasons = new List<string>();

        foreach (var item in items.Where(i => !string.IsNullOrEmpty(i.Reasons)))
        {
            try
            {
                var reasons = JsonSerializer.Deserialize<string[]>(item.Reasons!);
                if (reasons != null)
                {
                    allReasons.AddRange(reasons);
                }
            }
            catch (JsonException)
            {
                continue;
            }
        }

        return allReasons
            .GroupBy(r => r, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .Take(5)
            .Select(g => g.Key)
            .ToList();
    }
}

