using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// Per-(domain, rejection_category) recommendation: extraction feedback
/// has accumulated 3+ similar rejections that the learning pipeline
/// hasn't processed into a rule yet. Surfaces the pattern so the operator
/// can either trigger learning manually or create a rule from the
/// Insights tab's flow.
/// </summary>
public sealed class UnlearnedPatternsRecommendation : IRecommendationProvider
{
    public string ProviderKey => "unlearned-patterns";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        // Self-contained SQL — avoids depending on the extraction-feedback
        // repository's interface shape (which differs across the codebase).
        // ExtractionFeedback table is exposed via SailboatNexusContext.
        var since = ctx.NowUtc.AddDays(-30);

        // Defensive: the ExtractionFeedback DbSet may not be registered in
        // all test contexts; wrap in try/catch via reflection check.
        var dbSet = ctx.Db.GetType().GetProperty("ExtractionFeedbacks");
        if (dbSet is null) yield break;

        var grouped = await ctx.Db.Set<SailNexus.Models.SemanticIntelligence.ExtractionFeedback>()
            .Where(f => f.RejectedAt >= since && !f.LearningProcessed)
            .GroupBy(f => new { f.Domain, f.RejectionCategory })
            .Select(g => new
            {
                Domain = g.Key.Domain,
                Category = g.Key.RejectionCategory,
                Count = g.Count(),
                Confidence = g.Average(f => f.PatternConfidence),
            })
            .Where(g => g.Count >= 3)
            .OrderByDescending(g => g.Count)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var row in grouped)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var domain = string.IsNullOrEmpty(row.Domain) ? "(unknown)" : row.Domain;
            var category = string.IsNullOrEmpty(row.Category) ? "(unspecified)" : row.Category;
            var safeDomain = SanitizeIdSegment(domain);
            var safeCategory = SanitizeIdSegment(category);

            yield return new LearningRecommendationCardDto
            {
                Id = $"rec:unlearned-patterns:{safeDomain}:{safeCategory}",
                Type = "data_collection",
                Title = $"{row.Count} unlearned rejections on {domain}",
                Description =
                    $"{row.Count} moderator rejections of type \"{category}\" on {domain} in the last 30 days " +
                    $"haven't been processed into a learning rule yet (avg confidence {row.Confidence:P0}). " +
                    $"Proposing a rule from this pattern would let the extractor avoid the failure next time.",
                Priority = row.Count >= 10 ? "high" : "medium",
                Confidence = (decimal)Math.Clamp(row.Confidence, 0d, 1d),
                ExpectedImprovement = 0.15m,
                Effort = "medium",
                Timeline = "This week",
                Steps =
                {
                    "Open Insights tab and look for the matching pattern card",
                    "Use \"Create rule from this insight\" to propose a rule",
                    "Or: trigger the extraction-feedback learning job manually so the pattern processes",
                },
                Metrics = { "unlearned_pattern_count", "pattern_confidence" },
                ScraperIds = new List<int>(),
                RuleIds = new List<int>(),
                GeneratedAt = ctx.NowUtc,
                MetricKey = "unlearned_pattern_count",
            };
        }
    }

    // Keep ids short + safe for URL paths. Underscores in the original
    // values are preserved; colons / slashes get replaced so the
    // tokenized id stays parseable.
    private static string SanitizeIdSegment(string raw) =>
        raw.Replace(":", "_").Replace("/", "_").Replace(" ", "_");
}
