namespace SailNexus.DTOs.Semantic;

public class LearningSystemStatisticsDto
{
    public int TotalLearningEvents { get; set; }
    public int SuccessfulAdaptations { get; set; }
    public int FailedAdaptations { get; set; }
    public int ModelsTrainedCount { get; set; }
    public int PatternsDiscovered { get; set; }
    public int RulesCreated { get; set; }
    public int ActiveRules { get; set; }
    public int InactiveRules { get; set; }
    public decimal AverageImprovementRate { get; set; }
    public decimal AveragePerformanceImprovement { get; set; }
    public decimal LearningEfficiency { get; set; }
    public decimal AdaptationSuccessRate { get; set; }
    public decimal AverageLearningValue { get; set; }
    public int TotalAdaptationsApplied { get; set; }
    public int TotalPatternsDiscovered { get; set; }

    /// <summary>
    /// Performance metrics for learning rules
    /// </summary>
    public List<RulePerformanceDto> RulePerformance { get; set; } = new();

    /// <summary>
    /// Learning effectiveness over time
    /// </summary>
    public List<LearningEffectivenessDataPointDto> EffectivenessOverTime { get; set; } = new();

    /// <summary>
    /// Learning categories breakdown
    /// </summary>
    public LearningCategoriesBreakdownDto CategoriesBreakdown { get; set; } = new();

    /// <summary>
    /// Recent learning outcomes
    /// </summary>
    public List<LearningOutcomeDto> RecentOutcomes { get; set; } = new();

    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// DTO for rule performance metrics
/// </summary>
public class RulePerformanceDto
{
    public int RuleId { get; set; }
    public string RuleName { get; set; } = "";
    public string RuleType { get; set; } = "";
    public int ApplicationCount { get; set; }
    public int SuccessCount { get; set; }
    /// <summary>Ratio 0.0–1.0 of successful applications over total applications in window.</summary>
    public decimal SuccessRate { get; set; }
    public decimal AverageImpact { get; set; }
    /// <summary>Rule's current performance score (0.0–1.0). Maintained by the optimizer.</summary>
    public decimal PerformanceScore { get; set; }
    public decimal ConfidenceScore { get; set; }
    public int Priority { get; set; }
    public int? ScraperId { get; set; }
    public string? RuleCategory { get; set; }
    public DateTime LastApplied { get; set; }
    public DateTime? LastEvaluation { get; set; }
    public bool IsActive { get; set; }
}

/// <summary>
/// DTO for learning effectiveness data points
/// </summary>
public class LearningEffectivenessDataPointDto
{
    public DateTime Date { get; set; }
    public decimal LearningValue { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public int RulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
    public decimal OverallEffectiveness { get; set; }
}

public class AdaptiveLearningRuleDto
{
    public int Id { get; set; }
    public string RuleId { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string? RuleDescription { get; set; }
    public string RuleType { get; set; } = "";
    public string? RuleCategory { get; set; }
    public int Priority { get; set; }
    public decimal ConfidenceScore { get; set; }
    public decimal ImpactScore { get; set; }
    public int ApplicationCount { get; set; }
    public int SuccessCount { get; set; }
    public decimal? SuccessRate { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastAppliedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Rule conditions (when to apply the rule)
    /// </summary>
    public List<RuleConditionDto> Conditions { get; set; } = new();

    /// <summary>
    /// Rule actions (what to do when conditions are met)
    /// </summary>
    public List<RuleActionDto> Actions { get; set; } = new();

    /// <summary>
    /// Rule action parameters
    /// </summary>
    public RuleActionParametersDto ActionParameters { get; set; } = new();

    /// <summary>
    /// Rule performance metrics
    /// </summary>
    public RulePerformanceMetrics PerformanceMetrics { get; set; } = new();
}