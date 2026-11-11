using Microsoft.EntityFrameworkCore;
using System.Runtime.CompilerServices;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.AdaptiveLearning.Providers.Insights;

/// <summary>
/// Compares this week's rule-deactivation count to last week's. A 30%+
/// jump means something changed materially — bad rules being shipped,
/// data pipeline regression, anti-bot escalation — and warrants
/// investigation.
/// </summary>
public sealed class DeactivationTrendInsight : IInsightProvider
{
    public string ProviderKey => "deactivation-trend";

    public async IAsyncEnumerable<LearningInsightCardDto> GenerateAsync(
        ProviderContext ctx, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var thisWeekStart = ctx.NowUtc.AddDays(-7);
        var lastWeekStart = ctx.NowUtc.AddDays(-14);

        var thisWeek = await ctx.Db.AdaptiveLearningRules
            .CountAsync(r => r.DeactivatedAt != null
                          && r.DeactivatedAt > thisWeekStart
                          && r.DeactivatedAt <= ctx.NowUtc,
                cancellationToken);

        var lastWeek = await ctx.Db.AdaptiveLearningRules
            .CountAsync(r => r.DeactivatedAt != null
                          && r.DeactivatedAt > lastWeekStart
                          && r.DeactivatedAt <= thisWeekStart,
                cancellationToken);

        // Don't fire on noise: need at least 5 this week + something last week to compare.
        if (thisWeek < 5 || lastWeek == 0) yield break;
        var deltaPct = (double)(thisWeek - lastWeek) / lastWeek;
        if (Math.Abs(deltaPct) < 0.30) yield break;

        var isoWeek = System.Globalization.ISOWeek.GetWeekOfYear(ctx.NowUtc);
        var rising = deltaPct > 0;

        yield return new LearningInsightCardDto
        {
            Id = $"insight:deactivation-trend:{ctx.NowUtc.Year}-W{isoWeek:00}",
            Type = "anomaly",
            Category = "Lifecycle",
            Title = rising
                ? $"Deactivations up {deltaPct:P0} this week ({thisWeek} vs {lastWeek})"
                : $"Deactivations down {-deltaPct:P0} this week ({thisWeek} vs {lastWeek})",
            Description = rising
                ? $"The optimizer + admins deactivated {thisWeek} rules in the last 7 days, " +
                  $"vs {lastWeek} the week before. A jump like this usually means a data-source " +
                  $"regression, an anti-bot escalation, or a bad batch of proposed rules. " +
                  $"Check the Events tab for the deactivation reasons."
                : $"Deactivations dropped from {lastWeek} to {thisWeek} this week — usually a healthy " +
                  $"sign that rules are stabilizing, but worth confirming the optimizer is still running.",
            Confidence = (decimal)Math.Min(1d, Math.Abs(deltaPct) * 1.5),
            Impact = rising ? "high" : "low",
            Actionable = rising,
            Recommendations = rising
                ? new List<string>
                {
                    "Open Events tab → filter EventCategory=RuleLifecycle this week",
                    "Group by DeactivationCategory — is the spike Manual, PoorPerformance, or OrphanedScraper?",
                    "If PoorPerformance: a data source likely regressed; check anti-bot health",
                }
                : new List<string>(),
            DataEvidence = new List<object> { new { thisWeek, lastWeek, deltaPct } },
            ValidFrom = thisWeekStart,
            ValidTo = ctx.NowUtc,
            Tags = { "deactivations", rising ? "spike" : "decline" },
        };
    }
}
