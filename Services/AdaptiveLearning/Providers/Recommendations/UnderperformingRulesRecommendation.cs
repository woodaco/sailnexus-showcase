using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// One recommendation per active rule whose success rate sits below the
/// operator-configured <c>PerformanceThreshold</c> AND has at least 5
/// applications (so brand-new rules with one bad result aren't flagged).
/// The optimizer would deactivate these on its next run; this surfaces
/// them earlier with the rule context an operator might want to review.
/// </summary>
public sealed class UnderperformingRulesRecommendation : IRecommendationProvider
{
    public string ProviderKey => "underperforming-rule";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var threshold = ctx.Config.PerformanceThreshold;
        var critical = threshold - 0.2m;

        var rows = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.IsActive
                        && r.ApplicationCount >= 5
                        && r.PerformanceScore < threshold)
            .OrderBy(r => r.PerformanceScore)
            .Take(20)
            .Select(r => new
            {
                r.Id,
                r.RuleName,
                r.RuleType,
                r.ScraperId,
                r.Domain,
                r.FieldName,
                r.PerformanceScore,
                r.ApplicationCount,
                r.SuccessCount,
            })
            .ToListAsync(cancellationToken);

        foreach (var r in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var successPct = r.ApplicationCount > 0
                ? (decimal)r.SuccessCount / r.ApplicationCount
                : 0m;
            var isCritical = r.PerformanceScore < critical;
            yield return new LearningRecommendationCardDto
            {
                Id = $"rec:underperforming-rule:{r.ScraperId}:{r.Id}",
                Type = "rule_optimization",
                Title = isCritical
                    ? $"Critical: rule \"{r.RuleName}\" underperforming"
                    : $"Rule \"{r.RuleName}\" below threshold",
                Description =
                    $"{r.RuleType} rule on scraper #{r.ScraperId}" +
                    (string.IsNullOrEmpty(r.Domain) ? "" : $" / {r.Domain}") +
                    (string.IsNullOrEmpty(r.FieldName) ? "" : $" → {r.FieldName}") +
                    $". Performance {r.PerformanceScore:P0} over {r.ApplicationCount} applications " +
                    $"({successPct:P0} success rate) — threshold is {threshold:P0}.",
                Priority = isCritical ? "critical" : "high",
                Confidence = Math.Min(1m, r.ApplicationCount / 50m + 0.4m),
                ExpectedImprovement = threshold - r.PerformanceScore,
                Effort = "low",
                Timeline = "This week",
                Steps =
                {
                    $"Open Rules tab → search for rule #{r.Id}",
                    "Review the application history to see WHY the rule fails",
                    "Either deactivate (the optimizer will do this anyway), or edit the conditions/actions to fix it",
                },
                Metrics = { "performance_score", "success_rate" },
                ScraperIds = { r.ScraperId },
                RuleIds = { r.Id },
                GeneratedAt = ctx.NowUtc,
                MetricKey = "avg_performance",
            };
        }
    }
}
