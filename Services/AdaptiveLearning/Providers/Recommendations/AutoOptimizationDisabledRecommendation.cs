using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Recommendations;

/// <summary>
/// Surfaces a single recommendation when <c>AutoOptimization</c> is off
/// AND active rule count > 10. Manual optimization-button-pressing
/// doesn't scale; if the operator has more than a handful of rules they
/// almost certainly want the recurring optimizer to run.
/// </summary>
public sealed class AutoOptimizationDisabledRecommendation : IRecommendationProvider
{
    public string ProviderKey => "autoopt-disabled";

    public async IAsyncEnumerable<LearningRecommendationCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (ctx.Config.AutoOptimization) yield break;

        var activeRuleCount = await ctx.Db.AdaptiveLearningRules
            .CountAsync(r => r.IsActive, cancellationToken);
        if (activeRuleCount <= 10) yield break;

        yield return new LearningRecommendationCardDto
        {
            Id = "rec:autoopt-disabled",
            Type = "parameter_tuning",
            Title = "Auto-optimization is disabled",
            Description =
                $"You have {activeRuleCount} active learning rules but the recurring optimizer is off. " +
                $"Manual runs don't scale; underperforming rules will accumulate until you click Optimize.",
            Priority = activeRuleCount >= 50 ? "high" : "medium",
            Confidence = 0.95m,
            ExpectedImprovement = 0.15m,
            Effort = "low",
            Timeline = "Immediate",
            Steps =
            {
                "Open Adaptive learning → Configuration",
                "Toggle Auto Optimization on",
                $"Confirm OptimizationFrequency ({ctx.Config.OptimizationFrequency}) suits your scrape cadence",
                "Save",
            },
            Metrics = { "active_rules", "auto_optimization" },
            ScraperIds = new List<int>(),
            RuleIds = new List<int>(),
            GeneratedAt = ctx.NowUtc,
            MetricKey = "active_rule_count",
        };
    }
}
