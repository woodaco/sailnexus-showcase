using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Detects rules whose application success rate over the last 7 days
/// differs materially (≥ 0.2) from the rule's current
/// <c>PerformanceScore</c>. The optimizer's window is wider (per
/// <c>OptimizerWindowDays</c> config), so this surfaces drift earlier
/// than the optimizer catches it.
/// </summary>
public sealed class RulePerformanceShiftInsight : IInsightProvider
{
    private const int RecentDays = 7;
    private const int MinApplications = 10;
    private const double DriftThreshold = 0.20d;

    public string ProviderKey => "perf-shift";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var since = ctx.NowUtc.AddDays(-RecentDays);

        // Aggregate per-rule over the recent window, then join back to
        // the rule's current PerformanceScore in-memory (the comparison
        // is cheap once both sides are loaded).
        var recent = await ctx.Db.AdaptiveLearningRuleApplications
            .Where(a => a.AppliedAt >= since)
            .GroupBy(a => a.RuleId)
            .Select(g => new
            {
                RuleId = g.Key,
                Total = g.Count(),
                Succeeded = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded),
            })
            .Where(g => g.Total >= MinApplications)
            .ToListAsync(cancellationToken);
        if (recent.Count == 0) yield break;

        var ruleIds = recent.Select(r => r.RuleId).ToList();
        var rules = await ctx.Db.AdaptiveLearningRules
            .Where(r => ruleIds.Contains(r.Id))
            .Select(r => new { r.Id, r.RuleName, r.PerformanceScore, r.ScraperId })
            .ToListAsync(cancellationToken);
        var ruleMap = rules.ToDictionary(r => r.Id);

        foreach (var r in recent)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!ruleMap.TryGetValue(r.RuleId, out var rule)) continue;
            var recentRate = (decimal)r.Succeeded / r.Total;
            var drift = recentRate - rule.PerformanceScore;
            if (Math.Abs(drift) < (decimal)DriftThreshold) continue;

            var improving = drift > 0;
            var direction = improving ? "up" : "down";

            yield return new LearningInsightCardDto
            {
                Id = $"insight:perf-shift:{r.RuleId}:{direction}",
                Type = improving ? "opportunity" : "anomaly",
                Category = "Performance",
                Title = improving
                    ? $"Rule \"{rule.RuleName}\" improving {drift:P0}"
                    : $"Rule \"{rule.RuleName}\" regressed {-drift:P0}",
                Description = improving
                    ? $"Recent 7-day success rate is {recentRate:P0}, vs the rule's stored PerformanceScore " +
                      $"of {rule.PerformanceScore:P0}. The next optimizer pass should bump priority and lock in the gain."
                    : $"Recent 7-day success rate is {recentRate:P0}, vs the rule's stored PerformanceScore " +
                      $"of {rule.PerformanceScore:P0}. The optimizer may deactivate this rule on its next pass.",
                Confidence = Math.Min(1m, (decimal)r.Total / 50m + 0.5m),
                Impact = improving ? "medium" : "high",
                Actionable = !improving,
                Recommendations = improving
                    ? new List<string>()
                    : new List<string>
                    {
                        "Open Rule detail page and review the application history",
                        "Look for a date when the success rate dropped — usually a source-page change",
                        "Either edit the rule's conditions/actions, or let the optimizer deactivate it",
                    },
                DataEvidence = new List<object>
                {
                    new { r.RuleId, r.Total, r.Succeeded, recentRate, oldScore = rule.PerformanceScore, drift },
                },
                ValidFrom = since,
                ValidTo = ctx.NowUtc,
                Tags = { direction == "up" ? "improving" : "regressing" },
            };
        }
    }
}
