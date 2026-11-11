using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Highlights domains with the best and worst rule application success
/// rates over the last 14 days. Requires at least 50 applications for a
/// domain to qualify (otherwise sample size is meaningless).
/// </summary>
public sealed class DomainExtractionQualityInsight : IInsightProvider
{
    private const int MinApplications = 50;

    public string ProviderKey => "domain-quality";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var since = ctx.NowUtc.AddDays(-14);

        var rows = await ctx.Db.AdaptiveLearningRuleApplications
            .Where(a => a.AppliedAt >= since && a.Domain != null && a.Domain != "")
            .GroupBy(a => a.Domain!)
            .Select(g => new
            {
                Domain = g.Key,
                Total = g.Count(),
                Succeeded = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded),
            })
            .Where(x => x.Total >= MinApplications)
            .ToListAsync(cancellationToken);
        if (rows.Count < 2) yield break;

        var ranked = rows
            .Select(r => new { r.Domain, r.Total, r.Succeeded, SuccessRate = (double)r.Succeeded / r.Total })
            .OrderByDescending(r => r.SuccessRate)
            .ToList();
        var best = ranked.First();
        var worst = ranked.Last();
        if (best.Domain == worst.Domain) yield break;

        yield return new LearningInsightCardDto
        {
            Id = $"insight:domain-quality:{best.Domain}",
            Type = "pattern",
            Category = "Quality",
            Title = $"{best.Domain}: {best.SuccessRate:P0} success rate (best)",
            Description =
                $"Over the last 14 days, {best.Total} rule applications on {best.Domain} succeeded " +
                $"{best.SuccessRate:P0} of the time — the highest in the system.",
            Confidence = (decimal)Math.Min(1d, best.Total / 500d + 0.6d),
            Impact = "low",
            Actionable = false,
            DataEvidence = new List<object> { new { best.Domain, best.Total, best.Succeeded, best.SuccessRate } },
            ValidFrom = since,
            ValidTo = ctx.NowUtc,
            Tags = { best.Domain, "best-domain" },
        };

        if (worst.SuccessRate < best.SuccessRate - 0.2d)
        {
            yield return new LearningInsightCardDto
            {
                Id = $"insight:domain-quality:{worst.Domain}",
                Type = "risk",
                Category = "Quality",
                Title = $"{worst.Domain}: {worst.SuccessRate:P0} success rate (worst)",
                Description =
                    $"Over the last 14 days, {worst.Total} rule applications on {worst.Domain} succeeded " +
                    $"only {worst.SuccessRate:P0} of the time. Likely indicators: stale selectors, " +
                    $"unmapped page templates, or anti-bot interference reaching the parser.",
                Confidence = (decimal)Math.Min(1d, worst.Total / 500d + 0.6d),
                Impact = "high",
                Actionable = true,
                Recommendations =
                {
                    $"Open Rules tab → filter by Domain={worst.Domain}",
                    "Sample failed applications; check if a single selector regressed",
                    "Review FlareSolverr / extraction-pipeline logs for the same window",
                },
                DataEvidence = new List<object> { new { worst.Domain, worst.Total, worst.Succeeded, worst.SuccessRate } },
                ValidFrom = since,
                ValidTo = ctx.NowUtc,
                Tags = { worst.Domain, "worst-domain" },
            };
        }
    }
}
