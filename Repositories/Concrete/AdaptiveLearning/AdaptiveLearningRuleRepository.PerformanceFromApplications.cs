using Microsoft.EntityFrameworkCore;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public partial class AdaptiveLearningRuleRepository
{
    public async Task<List<RulePerformanceAggregate>> GetPerformanceFromApplicationsAsync(
        int? scraperId,
        DateTime? from,
        DateTime? to,
        bool includeRulesWithNoApplications = true,
        CancellationToken cancellationToken = default)
    {
        var rulesQuery = _context.AdaptiveLearningRules.AsNoTracking().AsQueryable();
        if (scraperId.HasValue)
        {
            rulesQuery = rulesQuery.Where(r => r.ScraperId == scraperId.Value);
        }
        var rules = await rulesQuery.ToListAsync(cancellationToken);
        if (rules.Count == 0)
        {
            return new List<RulePerformanceAggregate>();
        }

        var ruleIds = rules.Select(r => r.Id).ToList();
        var appsQuery = _context.AdaptiveLearningRuleApplications
            .AsNoTracking()
            .Where(a => ruleIds.Contains(a.RuleId));
        if (from.HasValue)
        {
            appsQuery = appsQuery.Where(a => a.AppliedAt >= from.Value);
        }
        if (to.HasValue)
        {
            appsQuery = appsQuery.Where(a => a.AppliedAt <= to.Value);
        }

        // Aggregate in SQL — group by RuleId, count outcomes, last AppliedAt.
        var grouped = await appsQuery
            .GroupBy(a => a.RuleId)
            .Select(g => new
            {
                RuleId = g.Key,
                ApplicationCount = g.Count(),
                SuccessCount = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Succeeded),
                FailureCount = g.Count(a => a.Outcome == AdaptiveLearningRuleOutcome.Failed),
                AverageDurationMs = g.Average(a => (double)a.DurationMs),
                LastApplied = g.Max(a => a.AppliedAt),
            })
            .ToListAsync(cancellationToken);

        var groupMap = grouped.ToDictionary(g => g.RuleId);

        var results = new List<RulePerformanceAggregate>(rules.Count);
        foreach (var rule in rules)
        {
            groupMap.TryGetValue(rule.Id, out var agg);
            var appCount = agg?.ApplicationCount ?? 0;
            if (appCount == 0 && !includeRulesWithNoApplications)
            {
                continue;
            }
            var successCount = agg?.SuccessCount ?? 0;
            var successRate = appCount > 0 ? (decimal)successCount / appCount : 0m;

            // Average impact heuristic: rule's stored ImpactScore weighted by
            // how reliably the rule actually fires (success rate) on the
            // application set. Beats reading PerformanceImprovement out of
            // the legacy AdaptiveLearningResults log, which doesn't carry
            // per-application data.
            var averageImpact = appCount > 0
                ? Math.Round(rule.ImpactScore * successRate, 4)
                : 0m;

            results.Add(new RulePerformanceAggregate(
                RuleId: rule.Id,
                RuleName: rule.RuleName,
                RuleType: rule.RuleType,
                RuleCategory: rule.RuleCategory,
                ScraperId: rule.ScraperId,
                IsActive: rule.IsActive,
                ApplicationCount: appCount,
                SuccessCount: successCount,
                SuccessRate: Math.Round(successRate, 4),
                AverageImpact: averageImpact,
                PerformanceScore: rule.PerformanceScore,
                ConfidenceScore: rule.ConfidenceScore,
                Priority: rule.Priority,
                LastApplied: agg?.LastApplied ?? rule.LastAppliedAt ?? rule.CreatedAt,
                LastAppliedAt: rule.LastAppliedAt,
                CreatedAt: rule.CreatedAt));
        }

        return results
            .OrderByDescending(p => p.SuccessRate)
            .ThenByDescending(p => p.ApplicationCount)
            .ToList();
    }
}
