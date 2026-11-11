using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Semantic;

/// <summary>
/// Real rule materialization. Queries AdaptiveLearningRule rows from the
/// repository — never synthesizes from AdaptiveLearningResult.RuleApplied
/// strings, never invents conditions/actions from rule names, never
/// generates fresh RuleIds on each call.
/// </summary>
public sealed class SemanticLearningRulesManager : ISemanticLearningRulesManager
{
    private readonly IAdaptiveLearningRuleRepository _learningRuleRepo;
    private readonly IScraperConfigurationRepository _scraperConfigRepo;
    private readonly ILogger<SemanticLearningRulesManager> _logger;

    public SemanticLearningRulesManager(
        IAdaptiveLearningRuleRepository learningRuleRepo,
        IScraperConfigurationRepository scraperConfigRepo,
        ILogger<SemanticLearningRulesManager> logger)
    {
        _learningRuleRepo = learningRuleRepo;
        _scraperConfigRepo = scraperConfigRepo;
        _logger = logger;
    }

    public async Task<List<AdaptiveLearningRuleDto>> GetActiveLearningRulesForScraperAsync(
        int scraperId, CancellationToken cancellationToken = default)
    {
        var rules = await _learningRuleRepo.GetActiveRulesForScraperAsync(scraperId, cancellationToken);
        var scraperName = await GetScraperNameAsync(scraperId, cancellationToken);

        return rules.Select(r => MapRule(r, scraperName)).ToList();
    }

    public async Task<LearningRuleEvaluation> EvaluateLearningRulePerformanceAsync(
        int ruleId, CancellationToken cancellationToken = default)
    {
        try
        {
            var perfData = await _learningRuleRepo.EvaluateRulePerformanceAsync(ruleId, cancellationToken);

            decimal Dec(string key, decimal fallback = 0m) =>
                perfData.TryGetValue(key, out var v) && v is decimal d ? d :
                perfData.TryGetValue(key, out var v2) && v2 is double db ? (decimal)db :
                perfData.TryGetValue(key, out var v3) && v3 is int i ? i :
                fallback;
            int Int(string key, int fallback = 0) =>
                perfData.TryGetValue(key, out var v) && v is int i ? i :
                perfData.TryGetValue(key, out var v2) && v2 is long l ? (int)l :
                fallback;
            DateTime Dt(string key) =>
                perfData.TryGetValue(key, out var v) && v is DateTime dt ? dt : default;
            string Str(string key) =>
                perfData.TryGetValue(key, out var v) ? (v?.ToString() ?? "") : "";

            var successRate = Dec("application_count") > 0
                ? (double)Dec("success_count") / (double)Dec("application_count")
                : 0d;

            var overallScore = (decimal)(successRate * 40.0) +
                               Math.Min(Dec("performance_score") * 30m, 30m) +
                               Math.Min(Dec("confidence_score") * 30m, 30m);
            var grade = overallScore switch
            {
                >= 80m => "A",
                >= 70m => "B",
                >= 60m => "C",
                >= 50m => "D",
                _ => "F",
            };

            var recommendations = perfData.TryGetValue("recommendation", out var recObj)
                ? new List<string> { recObj?.ToString() ?? "" }
                : new List<string>();

            return new LearningRuleEvaluation
            {
                RuleId = ruleId,
                RuleName = Str("rule_type"),
                ScraperId = Int("scraper_id"),
                TotalApplications = Int("application_count"),
                SuccessfulApplications = Int("success_count"),
                SuccessRate = Math.Round(successRate * 100, 2),
                OverallGrade = grade,
                OverallScore = (double)Math.Round(overallScore, 2),

                Performance = new LearningRulePerformanceMetrics
                {
                    AveragePerformanceImprovement = (double)Dec("performance_score"),
                    AverageConfidenceScore = (double)Dec("confidence_score"),
                    AverageLearningValue = (double)Dec("performance_score"),
                    TotalImpactValue = (double)(Dec("performance_score") * Int("application_count")),
                    ImpactPerDay = Int("application_count") > 0 && Dec("age_days") > 0
                        ? (double)((Dec("performance_score") * Int("application_count")) / Dec("age_days"))
                        : 0d,
                },

                Trends = new MarketTrendAnalysisDto
                {
                    OverallTrend = Str("effectiveness_trend"),
                    TrendStrength = (decimal)successRate,
                    TrendInsights = new List<TrendInsightDto>(),
                    SeasonalPatterns = new List<SeasonalPatternDto>(),
                },

                Ranking = new RankingInfo
                {
                    SuccessRateRank = 0,
                    ImprovementRank = 0,
                    TotalRulesCompared = 0,
                },

                ImprovementPatterns = new List<ImprovementPattern>(),

                TimeAnalysis = new TimeAnalysis
                {
                    FirstApplication = Dt("created_at"),
                    LastApplication = Dt("last_applied"),
                    DaysActive = Math.Max(1, (int)Dec("age_days")),
                    ApplicationsPerDay = Dec("age_days") > 0
                        ? Math.Round((double)Int("application_count") / (double)Dec("age_days"), 2)
                        : 0d,
                },

                Recommendations = recommendations,

                Context = new EvaluationContext
                {
                    EvaluationTimestamp = DateTime.UtcNow,
                    DataFreshness = Dt("last_applied"),
                },
            };
        }
        catch (ArgumentException)
        {
            return new LearningRuleEvaluation
            {
                RuleId = ruleId,
                Error = "Rule not found",
                Context = new EvaluationContext { EvaluationTimestamp = DateTime.UtcNow },
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error evaluating learning rule performance for {RuleId}", ruleId);
            return new LearningRuleEvaluation
            {
                RuleId = ruleId,
                Error = "Failed to evaluate rule performance",
                ErrorMessage = ex.Message,
                Context = new EvaluationContext { EvaluationTimestamp = DateTime.UtcNow },
            };
        }
    }

    private async Task<string> GetScraperNameAsync(int scraperId, CancellationToken cancellationToken)
    {
        var cfg = await _scraperConfigRepo.GetByIdAsync(scraperId, cancellationToken);
        return cfg?.Name ?? $"Deleted scraper #{scraperId}";
    }

    private static AdaptiveLearningRuleDto MapRule(AdaptiveLearningRule rule, string scraperName)
    {
        return new AdaptiveLearningRuleDto
        {
            Id = rule.Id,
            RuleId = rule.RuleId,
            RuleName = rule.RuleName,
            RuleDescription = rule.RuleDescription ?? "",
            RuleType = rule.RuleType,
            RuleCategory = rule.RuleCategory ?? "",
            IsActive = rule.IsActive,
            Priority = rule.Priority,
            Conditions = DeserializeConditions(rule.ConditionsJson),
            Actions = DeserializeActions(rule.ActionsJson),
            SuccessRate = rule.ApplicationCount > 0
                ? (decimal)rule.SuccessCount / rule.ApplicationCount
                : 0m,
            ImpactScore = rule.ImpactScore,
            ApplicationCount = rule.ApplicationCount,
            SuccessCount = rule.SuccessCount,
            LastAppliedAt = rule.LastAppliedAt,
            CreatedAt = rule.CreatedAt,
            ConfidenceScore = rule.ConfidenceScore,
        };
    }

    private static List<RuleConditionDto> DeserializeConditions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<RuleConditionDto>();
        try
        {
            var typed = System.Text.Json.JsonSerializer.Deserialize<List<RuleConditionDto>>(json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (typed is { Count: > 0 }) return typed;
        }
        catch (System.Text.Json.JsonException) { /* fall through to free-form */ }

        return new List<RuleConditionDto>
        {
            new() { ConditionType = "raw", Field = "json", Operator = "matches", Value = json },
        };
    }

    private static List<RuleActionDto> DeserializeActions(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<RuleActionDto>();
        try
        {
            var typed = System.Text.Json.JsonSerializer.Deserialize<List<RuleActionDto>>(json,
                new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            if (typed is { Count: > 0 }) return typed;
        }
        catch (System.Text.Json.JsonException) { /* fall through */ }

        return new List<RuleActionDto>
        {
            new() { ActionType = "raw", Target = "json", Parameters = new RuleActionParametersDto() },
        };
    }
}
