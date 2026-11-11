using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// Per-scraper recommendation: the scraper has active rules but zero
/// <c>AdaptiveLearningRuleApplication</c> rows in the last 14 days.
/// Either the scraper isn't running, or the extraction pipeline isn't
/// invoking the rules — either way the operator should investigate.
/// </summary>
public sealed class DormantScraperRecommendation : IRecommendationProvider
{
    public string ProviderKey => "dormant-scraper";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var since = ctx.NowUtc.AddDays(-14);

        // Scrapers with active rules
        var scrapersWithRules = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.IsActive)
            .GroupBy(r => r.ScraperId)
            .Select(g => new { ScraperId = g.Key, RuleCount = g.Count() })
            .ToListAsync(cancellationToken);
        if (scrapersWithRules.Count == 0) yield break;

        var ruleIds = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.IsActive)
            .Select(r => new { r.ScraperId, r.Id })
            .ToListAsync(cancellationToken);

        var activeByScraper = await ctx.Db.AdaptiveLearningRuleApplications
            .Where(a => a.AppliedAt >= since)
            .Join(ctx.Db.AdaptiveLearningRules, a => a.RuleId, r => r.Id,
                (a, r) => new { r.ScraperId })
            .GroupBy(x => x.ScraperId)
            .Select(g => new { ScraperId = g.Key, Apps = g.Count() })
            .ToListAsync(cancellationToken);
        var applied = activeByScraper.ToDictionary(x => x.ScraperId, x => x.Apps);

        foreach (var s in scrapersWithRules)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (applied.TryGetValue(s.ScraperId, out var apps) && apps > 0) continue;

            yield return new LearningRecommendationCardDto
            {
                Id = $"rec:dormant-scraper:{s.ScraperId}",
                Type = "data_collection",
                Title = $"Scraper #{s.ScraperId} has no rule applications in 14 days",
                Description =
                    $"This scraper owns {s.RuleCount} active rules but none have fired in the last 14 days. " +
                    $"Either the scraper hasn't run, or the extraction pipeline isn't invoking adaptive learning. " +
                    $"Without applications, the optimizer can't measure or refine these rules.",
                Priority = "low",
                Confidence = 0.85m,
                ExpectedImprovement = 0.0m,
                Effort = "medium",
                Timeline = "When convenient",
                Steps =
                {
                    "Check scraper run history — has it been disabled or stuck?",
                    "If running: verify the Python extraction pipeline is calling ExtractionAdaptiveLearner.apply_rules_for_field",
                    "If unused: consider deactivating the rules to keep the board clean",
                },
                Metrics = { "applications_14d", "active_rule_count" },
                ScraperIds = { s.ScraperId },
                RuleIds = new List<int>(),
                GeneratedAt = ctx.NowUtc,
                MetricKey = "active_rule_count",
            };
        }
    }
}
