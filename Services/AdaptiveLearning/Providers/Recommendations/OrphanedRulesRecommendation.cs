using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Enums;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// One recommendation per scraper whose recently-archived orphan-rule
/// count is non-trivial. The optimizer's orphan sweep auto-archives them
/// but operators benefit from seeing the consequence so they can decide
/// whether they actually meant to delete the scraper (or recreate it).
/// </summary>
public sealed class OrphanedRulesRecommendation : IRecommendationProvider
{
    public string ProviderKey => "orphaned-rules";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var since = ctx.NowUtc.AddDays(-7);

        var perScraper = await ctx.Db.AdaptiveLearningRules
            .Where(r => r.DeactivationCategory == LearningRuleDeactivationCategory.OrphanedScraper
                        && r.DeactivatedAt != null
                        && r.DeactivatedAt > since)
            .GroupBy(r => r.ScraperId)
            .Select(g => new { ScraperId = g.Key, Count = g.Count() })
            .Where(x => x.Count >= 3)
            .ToListAsync(cancellationToken);

        foreach (var row in perScraper)
        {
            cancellationToken.ThrowIfCancellationRequested();
            yield return new LearningRecommendationCardDto
            {
                Id = $"rec:orphaned-rules:{row.ScraperId}",
                Type = "strategy_change",
                Title = $"{row.Count} rules archived for deleted scraper #{row.ScraperId}",
                Description =
                    $"The orphan sweep auto-archived {row.Count} rules in the last 7 days because " +
                    $"their owning scraper (#{row.ScraperId}) was deleted. " +
                    $"If this was intentional, nothing to do — the rules are tagged OrphanedScraper. " +
                    $"If the scraper was deleted by accident, recreating it now will let you reactivate the rules.",
                Priority = "low",
                Confidence = 1.0m,
                ExpectedImprovement = 0.0m,
                Effort = "low",
                Timeline = "When convenient",
                Steps =
                {
                    "Confirm scraper deletion was intentional (check audit log)",
                    "If accidental: recreate the scraper, then bulk-reactivate the rules in the Rules tab",
                    "If intentional: nothing to do — orphan tag is permanent",
                },
                Metrics = { "orphan_rule_count" },
                ScraperIds = { row.ScraperId },
                RuleIds = new List<int>(),
                GeneratedAt = ctx.NowUtc,
                MetricKey = "active_rule_count",
            };
        }
    }
}
