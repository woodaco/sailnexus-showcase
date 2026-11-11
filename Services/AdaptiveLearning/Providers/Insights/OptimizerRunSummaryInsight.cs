using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.Enums;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Surfaces the most recent optimizer run as a pattern card so admins
/// can see "did the optimizer actually do anything?" without opening
/// the Events tab. Pulls the latest <c>AdaptiveLearningResult</c> row
/// with <see cref="LearningEventCategory.Optimization"/>.
/// </summary>
public sealed class OptimizerRunSummaryInsight : IInsightProvider
{
    public string ProviderKey => "optimizer-summary";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var latest = await ctx.Db.AdaptiveLearningResults
            .Where(r => r.EventCategory == LearningEventCategory.Optimization)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.CreatedAt,
                r.NewRulesCreated,
                r.AdaptationsApplied,
                r.PatternsDiscovered,
                r.Success,
                r.RuleApplied,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null) yield break;

        var ageHours = (ctx.NowUtc - latest.CreatedAt).TotalHours;
        var ageLabel = ageHours switch
        {
            < 1 => $"{(int)(ageHours * 60)} minutes ago",
            < 24 => $"{ageHours:F1} hours ago",
            < 24 * 7 => $"{ageHours / 24:F1} days ago",
            _ => latest.CreatedAt.ToString("yyyy-MM-dd"),
        };

        var dateKey = latest.CreatedAt.ToString("yyyy-MM-dd");

        yield return new LearningInsightCardDto
        {
            Id = $"insight:optimizer-summary:{dateKey}",
            Type = "pattern",
            Category = "Optimizer",
            Title = $"Optimizer ran {ageLabel}",
            Description =
                $"Latest optimization {(latest.Success ? "completed successfully" : "had errors")}. " +
                $"Adaptations applied: {latest.AdaptationsApplied}. " +
                $"New rules created: {latest.NewRulesCreated}. " +
                $"Patterns discovered: {latest.PatternsDiscovered}.",
            Confidence = 1.0m,
            Impact = latest.AdaptationsApplied > 0 ? "medium" : "low",
            Actionable = false,
            Recommendations = new List<string>(),
            DataEvidence = new List<object>
            {
                new { adaptationsApplied = latest.AdaptationsApplied,
                      newRulesCreated = latest.NewRulesCreated,
                      patternsDiscovered = latest.PatternsDiscovered },
            },
            ValidFrom = latest.CreatedAt,
            Tags = { "optimizer", latest.Success ? "success" : "failure" },
        };
    }
}
