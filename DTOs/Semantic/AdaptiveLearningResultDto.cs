namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for adaptive learning results
/// </summary>
public class AdaptiveLearningResultDto
{
    public int Id { get; set; }
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public string AnalysisId { get; set; } = "";
    public string? LearningEventId { get; set; }
    public decimal LearningValue { get; set; }
    public int NewRulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public int PatternsDiscovered { get; set; }
    public int ModelUpdates { get; set; }
    public string? LearningMode { get; set; }
    public long ProcessingTimeMs { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public bool IsActive { get; set; }

    /// <summary>
    /// Name or identifier of the rule that was applied during this learning session
    /// </summary>
    public string? RuleApplied { get; set; }

    /// <summary>
    /// Type of improvement achieved (performance, quality, content_extraction, error_handling, etc.)
    /// </summary>
    public string? ImprovementType { get; set; }

    /// <summary>
    /// Confidence score for this learning result (0.0 - 1.0)
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// When this learning result was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    /// <summary>
    /// Complete results data as JSON (includes all analysis results)
    /// </summary>
    public string? ResultsJson { get; set; }

    /// <summary>
    /// Session data used for learning
    /// </summary>
    public LearningSessionDataDto SessionData { get; set; } = new();

    /// <summary>
    /// Learning outcomes
    /// </summary>
    public LearningOutcomesDto Outcomes { get; set; } = new();

    /// <summary>
    /// Performance metrics used for learning
    /// </summary>
    public PerformanceMetricsData PerformanceMetrics { get; set; } = new();

    /// <summary>
    /// Recommendations generated from learning
    /// </summary>
    public List<LearningRecommendationDto> Recommendations { get; set; } = new();

    /// <summary>
    /// Specific adaptations made
    /// </summary>
    public List<LearningAdaptationDto> Adaptations { get; set; } = new();

    /// <summary>
    /// Learning rules created
    /// </summary>
    public List<AdaptiveLearningRuleDto> LearningRules { get; set; } = new();
}

/// <summary>
/// DTO for adaptive learning rules
/// </summary>
public class AdaptiveLearningRuleResultDto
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
}

/// <summary>
/// DTO for learning recommendations
/// </summary>
public class LearningRecommendationDto
{
    public string RecommendationType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Priority { get; set; } = "";
    public decimal Confidence { get; set; }
    public string? ExpectedImpact { get; set; }
    public List<string> ImplementationSteps { get; set; } = new();
    public LearningRecommendationParametersDto Parameters { get; set; } = new();
}

/// <summary>
/// DTO for learning adaptations
/// </summary>
public class LearningAdaptationDto
{
    public string AdaptationType { get; set; } = "";
    public string Component { get; set; } = "";
    public string Description { get; set; } = "";
    public AdaptationConfigurationDto OldConfiguration { get; set; } = new();
    public AdaptationConfigurationDto NewConfiguration { get; set; } = new();
    public decimal ExpectedImprovement { get; set; }
    public string? Reasoning { get; set; }
}

/// <summary>
/// DTO for rule conditions
/// </summary>
public class RuleConditionDto
{
    public string ConditionType { get; set; } = "";
    public string Field { get; set; } = "";
    public string Operator { get; set; } = "";
    public object Value { get; set; } = "";
    public string? LogicalOperator { get; set; } // AND, OR, NOT
}

/// <summary>
/// DTO for rule actions
/// </summary>
public class RuleActionDto
{
    public string ActionType { get; set; } = "";
    public string Target { get; set; } = "";
    public RuleActionParametersDto Parameters { get; set; } = new();
    public string? Description { get; set; }
}

/// <summary>
/// Request DTO for updating learning rule status
/// </summary>
public class UpdateLearningRuleRequest
{
    public int RuleId { get; set; }
    public bool? IsActive { get; set; }
    public int? Priority { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public string? UpdateReason { get; set; }
}

/// <summary>
/// Response DTO for learning system statistics
/// </summary>
public class AdaptiveLearningStatisticsDto
{
    public int TotalLearningEvents { get; set; }
    public int ActiveRules { get; set; }
    public int InactiveRules { get; set; }
    public decimal AverageLearningValue { get; set; }
    public decimal AveragePerformanceImprovement { get; set; }
    public int TotalAdaptationsApplied { get; set; }
    public int TotalPatternsDiscovered { get; set; }

    /// <summary>
    /// Learning effectiveness over time
    /// </summary>
    public List<LearningEffectivenessDto> EffectivenessOverTime { get; set; } = new();

    /// <summary>
    /// Rule performance breakdown
    /// </summary>
    public List<RulePerformanceDto> RulePerformance { get; set; } = new();

    public LearningCategoriesBreakdownDto LearningCategoriesBreakdown { get; set; } = new();
}

/// <summary>
/// DTO for learning effectiveness tracking
/// </summary>
public class LearningEffectivenessDto
{
    public DateTime Date { get; set; }
    public decimal LearningValue { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public int RulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
}

/// <summary>
/// DTO for rule performance tracking
/// </summary>
public class AdaptiveRulePerformanceDto
{
    public int RuleId { get; set; }
    public string RuleName { get; set; } = "";
    public string RuleType { get; set; } = "";
    public int ApplicationCount { get; set; }
    public int SuccessCount { get; set; }
    public decimal SuccessRate { get; set; }
    public decimal AverageImpact { get; set; }
    public DateTime LastApplied { get; set; }
}