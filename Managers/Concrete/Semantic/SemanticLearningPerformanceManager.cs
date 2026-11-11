using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticLearningPerformanceManager : ISemanticLearningPerformanceManager
{
    private readonly IAdaptiveLearningRuleRepository _learningRuleRepo;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SemanticLearningPerformanceManager> _logger;

    public SemanticLearningPerformanceManager(
        IAdaptiveLearningRuleRepository learningRuleRepo,
        IServiceProvider serviceProvider,
        ILogger<SemanticLearningPerformanceManager> logger)
    {
        _learningRuleRepo = learningRuleRepo;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<List<RulePerformanceDto>> GetAllLearningRulesPerformanceAsync(
        int? scraperId = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation(
                "Getting performance metrics for learning rules. ScraperId: {ScraperId}", scraperId);

            var aggregates = await _learningRuleRepo.GetPerformanceFromApplicationsAsync(
                scraperId, fromDate, toDate, includeRulesWithNoApplications: true, cancellationToken);

            return aggregates.Select(MapAggregateToDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all learning rules performance");
            return new List<RulePerformanceDto>();
        }
    }

    public async Task<RulePerformanceDto?> GetLearningRulePerformanceAsync(
        int ruleId,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var rule = await _learningRuleRepo.GetByIdAsync(ruleId, cancellationToken);
            if (rule is null)
            {
                _logger.LogWarning("Learning rule {RuleId} not found", ruleId);
                return null;
            }

            var aggregates = await _learningRuleRepo.GetPerformanceFromApplicationsAsync(
                rule.ScraperId, fromDate, toDate, includeRulesWithNoApplications: true, cancellationToken);
            var a = aggregates.FirstOrDefault(x => x.RuleId == ruleId);
            if (a is null)
            {
                return new RulePerformanceDto
                {
                    RuleId = rule.Id,
                    RuleName = rule.RuleName,
                    RuleType = rule.RuleType,
                    ApplicationCount = 0,
                    SuccessCount = 0,
                    SuccessRate = 0m,
                    AverageImpact = 0m,
                    LastApplied = rule.LastAppliedAt ?? rule.CreatedAt,
                    IsActive = rule.IsActive,
                };
            }

            return MapAggregateToDto(a);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting learning rule {RuleId} performance", ruleId);
            return null;
        }
    }

    public async Task<List<LearningEventDto>> GetLearningEventsAsync(
        int? scraperId = null,
        string? eventType = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int limit = 100,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var ctx = _serviceProvider.GetService(typeof(SailboatNexusContext)) as SailboatNexusContext;
            if (ctx is null)
            {
                _logger.LogError("SailboatNexusContext not registered; cannot load learning events");
                return new List<LearningEventDto>();
            }

            var q = ctx.AdaptiveLearningResults.AsNoTracking().AsQueryable();
            if (scraperId.HasValue) q = q.Where(r => r.ScraperId == scraperId.Value);
            if (fromDate.HasValue) q = q.Where(r => r.CreatedAt >= fromDate.Value);
            if (toDate.HasValue) q = q.Where(r => r.CreatedAt <= toDate.Value);

            var rows = await q
                .OrderByDescending(r => r.CreatedAt)
                .Take(limit * 2)
                .ToListAsync(cancellationToken);

            var events = rows.Select(result => new LearningEventDto
            {
                Id = result.AnalysisId,
                ScraperId = result.ScraperId,
                EventType = ClassifyEventType(result),
                Timestamp = result.CreatedAt,
                Description = BuildEventDescription(result),
                Impact = result.PerformanceImprovement > 0.1m
                    ? "high"
                    : result.PerformanceImprovement > 0m ? "medium" : "low",
                Metrics = new Dictionary<string, object>
                {
                    ["category"] = result.EventCategory.ToString(),
                    ["learningValue"] = result.LearningValue,
                    ["performanceImprovement"] = result.PerformanceImprovement,
                    ["rulesCreated"] = result.NewRulesCreated,
                    ["adaptationsApplied"] = result.AdaptationsApplied,
                    ["patternsDiscovered"] = result.PatternsDiscovered,
                    ["confidenceScore"] = result.ConfidenceScore,
                    ["ruleId"] = result.RuleId ?? 0,
                },
            }).ToList();

            if (!string.IsNullOrEmpty(eventType))
            {
                events = events.Where(e => e.EventType.Equals(eventType, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            return events.Take(limit).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting learning events");
            return new List<LearningEventDto>();
        }
    }

    public async Task<List<ScraperLearningProfileDto>> GetScraperLearningProfilesAsync(
        int? scraperId = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var aggregates = await _learningRuleRepo.GetPerformanceFromApplicationsAsync(
                scraperId, from: null, to: null,
                includeRulesWithNoApplications: true, cancellationToken);

            var profiles = aggregates
                .GroupBy(a => a.ScraperId)
                .Select(g =>
                {
                    var totalApps = g.Sum(a => a.ApplicationCount);
                    var successApps = g.Sum(a => a.SuccessCount);
                    var successRate = totalApps > 0 ? (decimal)successApps / totalApps : 0m;
                    var avgPerformance = g.Any() ? Math.Round(g.Average(a => a.AverageImpact), 4) : 0m;
                    var maturity = successRate > 0.7m
                        ? "Advanced"
                        : successRate > 0.4m ? "Intermediate" : "Developing";

                    return new ScraperLearningProfileDto
                    {
                        ScraperId = g.Key,
                        TotalRules = g.Count(),
                        ActiveRules = g.Count(a => a.IsActive),
                        AveragePerformance = avgPerformance,
                        LearningMaturity = maturity,
                        Strengths = BuildStrengths(successRate, totalApps, g.Count(a => a.IsActive)),
                        ImprovementAreas = BuildImprovementAreas(successRate, totalApps, g.Count(a => a.IsActive)),
                        RecentLearnings = new List<LearningEventDto>(),
                        PerformanceTrends = new List<PerformanceDataPointDto>(),
                        LastOptimization = g.Max(a => a.LastApplied),
                        NextOptimizationRecommended = g.Max(a => a.LastApplied).AddDays(7),
                    };
                })
                .OrderByDescending(p => p.AveragePerformance)
                .ToList();

            if (scraperId.HasValue)
            {
                profiles = profiles.Where(p => p.ScraperId == scraperId.Value).ToList();
            }

            return profiles;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper learning profiles");
            return new List<ScraperLearningProfileDto>();
        }
    }

    private static RulePerformanceDto MapAggregateToDto(RulePerformanceAggregate a) =>
        new()
        {
            RuleId = a.RuleId,
            RuleName = a.RuleName,
            RuleType = a.RuleType,
            RuleCategory = a.RuleCategory,
            ScraperId = a.ScraperId,
            ApplicationCount = a.ApplicationCount,
            SuccessCount = a.SuccessCount,
            SuccessRate = a.SuccessRate,
            AverageImpact = a.AverageImpact,
            PerformanceScore = a.PerformanceScore,
            ConfidenceScore = a.ConfidenceScore,
            Priority = a.Priority,
            LastApplied = a.LastApplied,
            LastEvaluation = a.LastAppliedAt,
            IsActive = a.IsActive,
        };

    private static string ClassifyEventType(AdaptiveLearningResult r) => r.EventCategory switch
    {
        LearningEventCategory.RuleLifecycle => r.Success ? "rule_created" : "rule_deactivated",
        LearningEventCategory.Optimization => r.Success ? "optimization_run" : "optimization_failed",
        LearningEventCategory.ExtractionFeedback => "extraction_feedback",
        LearningEventCategory.Recommendation => "recommendation_feedback",
        _ => r.Success ? "success" : "failure",
    };

    private static string BuildEventDescription(AdaptiveLearningResult r) => r.EventCategory switch
    {
        LearningEventCategory.RuleLifecycle when r.RuleId.HasValue =>
            $"Rule #{r.RuleId} {(r.Success ? "created" : "deactivated")}: {r.RuleApplied ?? "(unnamed)"}",
        LearningEventCategory.Optimization =>
            $"Optimizer for scraper {r.ScraperId}: {r.NewRulesCreated} new rules, {r.AdaptationsApplied} adaptations",
        LearningEventCategory.ExtractionFeedback =>
            $"Extraction feedback on scraper {r.ScraperId}: {r.PatternsDiscovered} patterns discovered",
        LearningEventCategory.Recommendation =>
            $"Recommendation feedback on scraper {r.ScraperId}",
        _ => $"Learning event for scraper {r.ScraperId}: {r.RuleApplied ?? "(none)"}",
    };

    private static List<string> BuildStrengths(decimal successRate, int totalApps, int activeRules)
    {
        var list = new List<string>();
        if (successRate >= 0.7m) list.Add($"High success rate ({Math.Round(successRate * 100, 1)}%)");
        if (totalApps >= 1000) list.Add("Heavy rule application volume");
        if (activeRules >= 10) list.Add($"{activeRules} active rules");
        return list;
    }

    private static List<string> BuildImprovementAreas(decimal successRate, int totalApps, int activeRules)
    {
        var list = new List<string>();
        if (successRate < 0.5m && totalApps > 0)
            list.Add($"Low success rate ({Math.Round(successRate * 100, 1)}%) — optimizer should prune");
        if (totalApps == 0)
            list.Add("No rule applications yet — extraction pipeline may not be invoking rules");
        if (activeRules == 0)
            list.Add("No active rules — onboarding required");
        return list;
    }
}
