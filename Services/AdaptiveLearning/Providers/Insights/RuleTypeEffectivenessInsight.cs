using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Highlights the best and worst rule-type effectiveness so operators
/// can see which categories deserve more vs less investment. Uses the
/// repo-level aggregate but recomputes here to avoid a hard repo dep
/// (the providers stay framework-light and re-runnable in tests).
/// </summary>
public sealed class RuleTypeEffectivenessInsight : IInsightProvider
{
    public string ProviderKey => "type-effectiveness";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var rows = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.IsActive)
            .GroupBy(r => r.RuleType)
            .Select(g => new
            {
                RuleType = g.Key,
                Count = g.Count(),
                AvgPerf = g.Average(r => (double?)r.PerformanceScore) ?? 0d,
            })
            .Where(x => x.Count >= 3)
            .ToListAsync(cancellationToken);
        if (rows.Count < 2) yield break;

        var sorted = rows.OrderByDescending(r => r.AvgPerf).ToList();
        var best = sorted.First();
        var worst = sorted.Last();
        if (best.RuleType == worst.RuleType) yield break;

        // Best
        yield return new LearningInsightCardDto
        {
            Id = $"insight:type-effectiveness:{best.RuleType}",
            Type = "pattern",
            Category = "Effectiveness",
            Title = $"{best.RuleType} rules lead the system at {best.AvgPerf:P0}",
            Description =
                $"Across {best.Count} active rules, {best.RuleType} averages " +
                $"{best.AvgPerf:P0} performance. " +
                $"This is the highest of any rule type.",
            Confidence = (decimal)Math.Min(1d, best.Count / 20d + 0.5d),
            Impact = "medium",
            Actionable = false,
            Recommendations = new List<string>(),
            DataEvidence = new List<object> { new { best.RuleType, best.Count, best.AvgPerf } },
            ValidFrom = ctx.NowUtc,
            Tags = { best.RuleType, "winner" },
        };

        // Worst (only if materially lower)
        if (worst.AvgPerf < best.AvgPerf - 0.15d)
        {
            yield return new LearningInsightCardDto
            {
                Id = $"insight:type-effectiveness:{worst.RuleType}",
                Type = "risk",
                Category = "Effectiveness",
                Title = $"{worst.RuleType} rules lag at {worst.AvgPerf:P0}",
                Description =
                    $"Across {worst.Count} active rules, {worst.RuleType} averages " +
                    $"{worst.AvgPerf:P0} performance — {(best.AvgPerf - worst.AvgPerf):P0} below the leader ({best.RuleType}). " +
                    $"Consider auditing how these rules are generated or whether the rule_type semantics still fit.",
                Confidence = (decimal)Math.Min(1d, worst.Count / 20d + 0.5d),
                Impact = "high",
                Actionable = true,
                Recommendations =
                {
                    $"Open Rules tab → filter by RuleType={worst.RuleType}",
                    "Sample 3-5 of the underperforming rules and look at their conditions/actions",
                    $"If the rule_type itself is the problem, raise an issue to refine the {worst.RuleType} extractor handler",
                },
                DataEvidence = new List<object> { new { worst.RuleType, worst.Count, worst.AvgPerf } },
                ValidFrom = ctx.NowUtc,
                Tags = { worst.RuleType, "underperforming" },
            };
        }
    }
}
