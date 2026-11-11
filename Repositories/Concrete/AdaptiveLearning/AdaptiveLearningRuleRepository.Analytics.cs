using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class AdaptiveLearningRuleRepository
{

    public async Task<Dictionary<string, object>> GetRuleStatisticsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating learning rule statistics");

            var totalRules = await _context.AdaptiveLearningRules.CountAsync(cancellationToken);

            if (totalRules == 0)
            {
                return new Dictionary<string, object>
                {
                    ["total_rules"] = 0,
                    ["active_rules"] = 0,
                    ["inactive_rules"] = 0
                };
            }

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.ScraperConfiguration)
                .ToListAsync(cancellationToken);

            var activeRules = rules.Where(r => r.IsActive).ToList();
            var inactiveRules = rules.Where(r => !r.IsActive).ToList();

            var confidenceScores = rules.Select(r => r.ConfidenceScore).ToList();
            var performanceScores = rules.Select(r => r.PerformanceScore).ToList();

            var statistics = new Dictionary<string, object>
            {
                ["total_rules"] = totalRules,
                ["active_rules"] = activeRules.Count,
                ["inactive_rules"] = inactiveRules.Count,
                ["average_confidence"] = Math.Round(confidenceScores.Average(), 4),
                ["min_confidence"] = confidenceScores.Min(),
                ["max_confidence"] = confidenceScores.Max(),
                ["average_performance"] = Math.Round(performanceScores.Average(), 4),
                ["min_performance"] = performanceScores.Min(),
                ["max_performance"] = performanceScores.Max(),
                ["high_performance_rules"] = rules.Count(r => r.PerformanceScore >= 0.8m),
                ["medium_performance_rules"] = rules.Count(r => r.PerformanceScore >= 0.6m && r.PerformanceScore < 0.8m),
                ["low_performance_rules"] = rules.Count(r => r.PerformanceScore < 0.6m),
                ["total_applications"] = rules.Sum(r => r.ApplicationCount),
                ["average_applications_per_rule"] = rules.Any() ? Math.Round(rules.Average(r => r.ApplicationCount), 2) : 0,
                ["rules_by_type"] = rules.GroupBy(r => r.RuleType).ToDictionary(g => g.Key, g => g.Count()),
                ["rules_by_scraper"] = rules.GroupBy(r => r.ScraperId).ToDictionary(g => g.Key, g => g.Count()),
                ["recently_applied_rules"] = rules.Count(r => r.LastAppliedAt.HasValue &&
                    r.LastAppliedAt.Value >= DateTime.UtcNow.AddDays(-7)),
                ["oldest_rule_age_days"] = rules.Any() ? (DateTime.UtcNow - rules.Min(r => r.CreatedAt)).TotalDays : 0,
                ["newest_rule_age_days"] = rules.Any() ? (DateTime.UtcNow - rules.Max(r => r.CreatedAt)).TotalDays : 0
            };

            _logger.LogDebug("Calculated statistics for {TotalRules} learning rules", totalRules);

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating learning rule statistics");
            throw;
        }
    }

    public async Task<List<AdaptiveLearningRule>> SearchAsync(
        string? searchTerm = null,
        List<int>? scraperIds = null,
        List<string>? ruleTypes = null,
        bool? isActive = null,
        decimal? minConfidence = null,
        decimal? minPerformanceScore = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Searching learning rules with filters: SearchTerm={SearchTerm}, ScraperIds={ScraperIds}, RuleTypes={RuleTypes}",
                searchTerm, scraperIds?.Count, ruleTypes?.Count);

            var query = _context.AdaptiveLearningRules
                .AsNoTracking()
                .Include(alr => alr.AdaptiveLearningResult)
                .Include(alr => alr.ScraperConfiguration)
                .AsQueryable();

            // Apply filters
            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                query = query.Where(alr =>
                    alr.RuleName.Contains(searchTerm) ||
                    alr.RuleType.Contains(searchTerm) ||
                    (alr.RuleDescription != null && alr.RuleDescription.Contains(searchTerm)) ||
                    (alr.ConditionsJson != null && alr.ConditionsJson.Contains(searchTerm)) ||
                    (alr.Domain != null && alr.Domain.Contains(searchTerm)) ||
                    (alr.FieldName != null && alr.FieldName.Contains(searchTerm)) ||
                    (alr.ScraperConfiguration != null && alr.ScraperConfiguration.Name.Contains(searchTerm)));
            }

            if (scraperIds?.Any() == true)
            {
                query = query.Where(alr => scraperIds.Contains(alr.ScraperId));
            }

            if (ruleTypes?.Any() == true)
            {
                query = query.Where(alr => ruleTypes.Contains(alr.RuleType));
            }

            if (isActive.HasValue)
            {
                query = query.Where(alr => alr.IsActive == isActive.Value);
            }

            if (minConfidence.HasValue)
            {
                query = query.Where(alr => alr.ConfidenceScore >= minConfidence.Value);
            }

            if (minPerformanceScore.HasValue)
            {
                query = query.Where(alr => alr.PerformanceScore >= minPerformanceScore.Value);
            }

            // Apply ordering
            query = query.OrderByDescending(alr => alr.PerformanceScore)
                         .ThenByDescending(alr => alr.ConfidenceScore)
                         .ThenByDescending(alr => alr.LastAppliedAt);

            // Apply pagination
            var results = await query.Skip(skip).Take(take).ToListAsync(cancellationToken);

            _logger.LogDebug("Search returned {Count} learning rules", results.Count);

            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching learning rules");
            throw;
        }
    }

    public async Task<Dictionary<string, decimal>> GetRuleEffectivenessByTypeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating rule effectiveness by type");

            var rules = await _context.AdaptiveLearningRules
                .AsNoTracking()
                .GroupBy(alr => alr.RuleType)
                .Select(g => new
                {
                    RuleType = g.Key,
                    AverageEffectiveness = g.Average(alr => alr.PerformanceScore),
                    RuleCount = g.Count(),
                    ActiveRules = g.Count(alr => alr.IsActive)
                })
                .ToListAsync(cancellationToken);

            var effectiveness = rules.ToDictionary(
                r => r.RuleType,
                r => Math.Round(r.AverageEffectiveness, 4)
            );

            _logger.LogDebug("Calculated effectiveness for {TypeCount} rule types", effectiveness.Count);

            return effectiveness;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating rule effectiveness by type");
            throw;
        }
    }

    public async Task<int> DeactivateUnderperformingRulesAsync(decimal minPerformanceThreshold, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Deactivating underperforming rules with threshold {MinPerformanceThreshold}",
                minPerformanceThreshold);

            var underperformingRules = await _context.AdaptiveLearningRules
                .Where(alr => alr.IsActive &&
                             alr.PerformanceScore < minPerformanceThreshold &&
                             alr.ApplicationCount >= 5) // Only deactivate rules that have been tested
                .ToListAsync(cancellationToken);

            if (!underperformingRules.Any())
            {
                _logger.LogInformation("No underperforming rules found for deactivation");
                return 0;
            }

            foreach (var rule in underperformingRules)
            {
                rule.IsActive = false;
                rule.UpdatedAt = DateTime.UtcNow;

                _logger.LogDebug("Deactivated underperforming rule {RuleId} (type: {RuleType}) with score {PerformanceScore}",
                    rule.Id, rule.RuleType, rule.PerformanceScore);
            }

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("Deactivated {Count} underperforming learning rules", underperformingRules.Count);

            return underperformingRules.Count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deactivating underperforming rules with threshold {MinPerformanceThreshold}",
                minPerformanceThreshold);
            throw;
        }
    }
}
