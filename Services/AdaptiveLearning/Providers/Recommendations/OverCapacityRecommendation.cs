using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// Per-scraper recommendation: active rule count is at or near the
/// <c>MaxRulesPerScraper</c> cap. The next optimizer run will start
/// pruning rules with <c>DeactivationCategory = Superseded</c> — better
/// to give the operator a heads-up so they can re-tune or raise the cap.
/// </summary>
public sealed class OverCapacityRecommendation : IRecommendationProvider
{
    public string ProviderKey => "overcap";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var cap = Math.Max(1, ctx.Config.MaxRulesPerScraper);
        var threshold = (int)Math.Ceiling(cap * 0.8);

        var perScraper = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.IsActive)
            .GroupBy(r => r.ScraperId)
            .Select(g => new { ScraperId = g.Key, Count = g.Count() })
            .Where(x => x.Count >= threshold)
            .ToListAsync(cancellationToken);

        foreach (var row in perScraper)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var pct = (double)row.Count / cap;
            var atOrOver = row.Count >= cap;
            yield return new LearningRecommendationCardDto
            {
                Id = $"rec:overcap:{row.ScraperId}",
                Type = "rule_optimization",
                Title = atOrOver
                    ? $"Scraper #{row.ScraperId} is over the rule cap"
                    : $"Scraper #{row.ScraperId} is near the rule cap",
                Description =
                    $"{row.Count} active rules vs cap {cap} ({pct:P0}). " +
                    (atOrOver
                        ? "The next optimizer pass will prune surplus rules as Superseded."
                        : "You're approaching the cap; consider tuning or raising MaxRulesPerScraper."),
                Priority = atOrOver ? "high" : "medium",
                Confidence = 0.9m,
                ExpectedImprovement = 0.1m,
                Effort = "low",
                Timeline = "This week",
                Steps =
                {
                    "Open Scrapers tab and select this scraper",
                    "Trigger Optimize manually OR raise MaxRulesPerScraper in Configuration",
                    "Review which rules get pruned — surplus often signals noisy proposals from feedback",
                },
                Metrics = { "rule_count", "cap_utilization" },
                ScraperIds = { row.ScraperId },
                RuleIds = new List<int>(),
                GeneratedAt = ctx.NowUtc,
                MetricKey = "active_rule_count",
            };
        }
    }
}
