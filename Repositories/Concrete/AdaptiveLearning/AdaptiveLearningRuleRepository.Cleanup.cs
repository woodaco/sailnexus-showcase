using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public partial class AdaptiveLearningRuleRepository
{
    public async Task<int> DeleteObsoleteRulesAsync(int retentionDays, decimal minEffectiveness, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);

        var deletedCount = await _context.AdaptiveLearningRules
            .Where(alr => !alr.IsActive &&
                         alr.CreatedAt <= cutoffDate &&
                         alr.PerformanceScore < minEffectiveness)
            .ExecuteDeleteAsync(cancellationToken);

        _logger.LogInformation("Deleted {DeletedCount} obsolete learning rules (retention={Days}d, minEff={Eff})",
            deletedCount, retentionDays, minEffectiveness);

        return deletedCount;
    }

    // ─────────────────────────────────────────────────────────────────────
    // Private helpers — all operate on the new AdaptiveLearningRuleApplication
    // collection. No JSON-blob parsing.
    // ─────────────────────────────────────────────────────────────────────

    private static void UpdatePerformanceScore(AdaptiveLearningRule rule, bool successful)
    {
        // EMA-style weighted update so single failures don't crater the score.
        // The optimizer is the canonical place for batch recomputation; this
        // path only handles the per-application drift.
        const decimal weight = 0.2m;
        var sample = successful ? 1.0m : 0.0m;
        rule.PerformanceScore = Math.Clamp(
            rule.PerformanceScore * (1 - weight) + sample * weight,
            0m, 1m);
    }

    private static string CalculateEffectivenessTrend(IReadOnlyList<AdaptiveLearningRuleApplication> apps)
    {
        if (apps.Count < 10) return "insufficient_data";

        var recent = apps.Take(5).ToList();
        var previous = apps.Skip(5).Take(5).ToList();
        if (recent.Count == 0 || previous.Count == 0) return "insufficient_data";

        var recentRate = recent.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded) / (double)recent.Count;
        var prevRate = previous.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded) / (double)previous.Count;

        if (recentRate > prevRate + 0.1) return "improving";
        if (recentRate < prevRate - 0.1) return "declining";
        return "stable";
    }

    private static decimal CalculateRuleStability(AdaptiveLearningRule rule, IReadOnlyList<AdaptiveLearningRuleApplication> apps)
    {
        var ageInDays = (decimal)Math.Max(1, (DateTime.UtcNow - rule.CreatedAt).TotalDays);
        var frequency = apps.Count / ageInDays;
        var stability = rule.PerformanceScore * 0.6m + Math.Min(frequency / 5m, 1m) * 0.4m;
        return Math.Clamp(stability, 0m, 1m);
    }

    private static string GeneratePerformanceRecommendation(AdaptiveLearningRule rule, IReadOnlyList<AdaptiveLearningRuleApplication> apps)
    {
        if (!rule.IsActive && rule.PerformanceScore < 0.3m)
            return "Consider deleting this rule - consistently underperforming and inactive";
        if (rule.PerformanceScore >= 0.8m && rule.ApplicationCount > 20)
            return "Excellent rule - consider using as template for similar scrapers";
        if (rule.PerformanceScore >= 0.6m && rule.ApplicationCount < 10)
            return "Promising rule - increase testing frequency to validate effectiveness";
        if (rule.PerformanceScore < 0.5m && rule.ApplicationCount > 10)
            return "Underperforming rule - review conditions and consider modification";

        return CalculateEffectivenessTrend(apps) switch
        {
            "improving" => "Rule showing improvement - continue monitoring",
            "declining" => "Rule effectiveness declining - investigate recent changes",
            "stable" => "Rule performing consistently - maintain current configuration",
            _ => "Insufficient data for specific recommendation",
        };
    }
}
