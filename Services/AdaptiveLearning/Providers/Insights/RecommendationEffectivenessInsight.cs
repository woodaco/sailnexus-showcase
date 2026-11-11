using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Enums;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Closes the loop on the recommendation lifecycle. Once 5+ outcomes
/// have been measured by <c>AdaptiveLearningOutcomeMeasurementJob</c>,
/// surfaces a single rolling-30-day card: how many recommendations
/// were accepted, and what fraction measurably improved their target
/// metric. Lets operators see whether the board is generating value.
/// </summary>
public sealed class RecommendationEffectivenessInsight : IInsightProvider
{
    private const int MeasuredThreshold = 5;
    private const int WindowDays = 30;

    public string ProviderKey => "rec-effectiveness";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var since = ctx.NowUtc.AddDays(-WindowDays);

        var outcomes = await ctx.Db.AdaptiveLearningRecommendationOutcomes
            .Where(o => o.AcceptedAt >= since)
            .Select(o => new
            {
                o.Action,
                o.MeasuredAt,
                o.ImprovementPct,
            })
            .ToListAsync(cancellationToken);
        var measured = outcomes.Where(o => o.MeasuredAt != null && o.ImprovementPct != null).ToList();
        if (measured.Count < MeasuredThreshold) yield break;

        var improvedCount = measured.Count(o => o.ImprovementPct > 0);
        var improvedPct = (decimal)improvedCount / measured.Count;
        var avgImprovement = measured.Average(o => (double)(o.ImprovementPct ?? 0));

        var weekTag = $"W{System.Globalization.ISOWeek.GetWeekOfYear(ctx.NowUtc):00}";
        yield return new LearningInsightCardDto
        {
            Id = $"insight:rec-effectiveness:{ctx.NowUtc:yyyy-MM}",
            Type = "pattern",
            Category = "Effectiveness",
            Title = $"{improvedPct:P0} of recommendations improved their target metric",
            Description =
                $"Past 30 days: {measured.Count} accepted recommendations / created rules had their target " +
                $"metric measured after a 7-day window. {improvedCount} ({improvedPct:P0}) showed measurable " +
                $"improvement, average {avgImprovement:P1}. " +
                $"{outcomes.Count - measured.Count} are still inside the measurement window.",
            Confidence = Math.Min(1m, (decimal)measured.Count / 20m + 0.5m),
            Impact = improvedPct >= 0.6m ? "medium" : (improvedPct >= 0.3m ? "low" : "high"),
            Actionable = improvedPct < 0.3m,
            Recommendations = improvedPct < 0.3m
                ? new List<string>
                {
                    "If most accepted recommendations didn't move the metric, the providers may be too noisy",
                    "Tighten provider thresholds (e.g. raise the underperforming-rule cutoff)",
                    "Consider whether the wrong MetricKey is being measured for the recommendation type",
                }
                : new List<string>(),
            DataEvidence = new List<object>
            {
                new { measured = measured.Count, improved = improvedCount, improvedPct, avgImprovement,
                      pendingMeasurement = outcomes.Count - measured.Count },
            },
            ValidFrom = since,
            ValidTo = ctx.NowUtc,
            Tags = { "outcomes", weekTag },
        };
    }
}
