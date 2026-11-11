using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public partial class AdaptiveLearningRuleRepository
{
    // ApplyRuleAsync was removed — applications now arrive over the
    // scraper:learning_rules stream and are persisted by
    // AdaptiveLearningEventConsumer.HandleRuleAppliedAsync, which writes
    // the AdaptiveLearningRuleApplication row + bumps aggregate counters
    // in one pass. There is no HTTP/repo-driven "apply" surface anymore.

    public async Task<Dictionary<string, object>> EvaluateRulePerformanceAsync(int ruleId, CancellationToken cancellationToken = default)
    {
        var rule = await _context.AdaptiveLearningRules
            .AsNoTracking()
            .Include(alr => alr.AdaptiveLearningResult)
            .Include(alr => alr.ScraperConfiguration)
            .FirstOrDefaultAsync(alr => alr.Id == ruleId, cancellationToken);

        if (rule == null)
            throw new ArgumentException($"Learning rule {ruleId} not found");

        var apps = await _context.Set<AdaptiveLearningRuleApplication>()
            .AsNoTracking()
            .Where(a => a.RuleId == ruleId)
            .OrderByDescending(a => a.AppliedAt)
            .Take(500)
            .ToListAsync(cancellationToken);

        var last30 = apps.Count(a => a.AppliedAt >= DateTime.UtcNow.AddDays(-30));
        var last7 = apps.Count(a => a.AppliedAt >= DateTime.UtcNow.AddDays(-7));
        var totalDays = Math.Max(1, (DateTime.UtcNow - rule.CreatedAt).TotalDays);

        var performance = new Dictionary<string, object>
        {
            ["rule_id"] = ruleId,
            ["rule_type"] = rule.RuleType,
            ["is_active"] = rule.IsActive,
            ["confidence_score"] = rule.ConfidenceScore,
            ["performance_score"] = rule.PerformanceScore,
            ["application_count"] = rule.ApplicationCount,
            ["success_count"] = rule.SuccessCount,
            ["last_applied"] = rule.LastAppliedAt!,
            ["created_at"] = rule.CreatedAt,
            ["updated_at"] = rule.UpdatedAt,
            ["age_days"] = (DateTime.UtcNow - rule.CreatedAt).TotalDays,
            ["applications_last_30_days"] = last30,
            ["applications_last_7_days"] = last7,
            ["average_applications_per_day"] = apps.Count / totalDays,
            ["effectiveness_trend"] = CalculateEffectivenessTrend(apps),
            ["rule_stability"] = CalculateRuleStability(rule, apps),
            ["recommendation"] = GeneratePerformanceRecommendation(rule, apps),
        };

        if (rule.ScraperConfiguration != null)
        {
            performance["scraper_id"] = rule.ScraperId;
            performance["scraper_name"] = rule.ScraperConfiguration.Name;
            performance["scraper_status"] = rule.ScraperConfiguration.Status;
        }

        return performance;
    }

    public async Task<bool> OptimizeRulesAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        // Optimization moved to AdaptiveLearningOptimizer (Services/AdaptiveLearning/).
        // This repository method remains only as a thin pass-through so callers
        // expecting the legacy interface still compile; new code should call
        // IAdaptiveLearningOptimizer.OptimizeAsync directly.
        _logger.LogDebug("AdaptiveLearningRuleRepository.OptimizeRulesAsync called for scraper {ScraperId} - delegating noop (use IAdaptiveLearningOptimizer)", scraperId);
        await Task.CompletedTask;
        return true;
    }
}
