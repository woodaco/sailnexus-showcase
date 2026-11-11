namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for pattern recognition results
/// </summary>
public class PatternRecognitionResultDto
{
    public int Id { get; set; }
    public int SemanticAnalysisResultId { get; set; }
    public string PatternId { get; set; } = "";
    public string PatternName { get; set; } = "";
    public string? PatternDescription { get; set; }
    public string PatternType { get; set; } = "";
    public string? PatternCategory { get; set; }
    public decimal ConfidenceScore { get; set; }
    public int Frequency { get; set; }
    public decimal PatternStrength { get; set; }
    public decimal BusinessImpactScore { get; set; }
    public decimal SuccessRate { get; set; }
    public DateTime DiscoveredAt { get; set; }
    public DateTime? LastObservedAt { get; set; }
    public bool IsActive { get; set; }
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Pattern examples and evidence
    /// </summary>
    public List<PatternExampleDto> Examples { get; set; } = new();

    /// <summary>
    /// Supporting evidence for the pattern
    /// </summary>
    public List<PatternEvidenceDto> SupportingEvidence { get; set; } = new();

    /// <summary>
    /// Feature importance rankings
    /// </summary>
    public Dictionary<string, decimal> FeatureImportance { get; set; } = new();

    public List<PatternRecommendationDto> ImplementationRecommendations { get; set; } = new();

    /// <summary>
    /// Pattern metadata
    /// </summary>
    public PatternMetadataDto? Metadata { get; set; }

    /// <summary>
    /// Learning patterns associated with this result
    /// </summary>
    public List<LearningPatternDto> LearningPatterns { get; set; } = new();
}

/// <summary>
/// DTO for pattern examples
/// </summary>
public class PatternExampleDto
{
    public string ExampleType { get; set; } = "";
    public string Description { get; set; } = "";
    public string Data { get; set; } = "";
    public decimal Relevance { get; set; }
    public string Source { get; set; } = "";
    public DateTime? Timestamp { get; set; }
}

public class PatternEvidenceDto
{
    public string EvidenceType { get; set; } = "";
    public string Evidence { get; set; } = "";
    public decimal Strength { get; set; }
    public string? Source { get; set; }
    public Dictionary<string, object> Properties { get; set; } = new();
}

/// <summary>
/// DTO for pattern recommendations
/// </summary>
public class PatternRecommendationDto
{
    public string RecommendationType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Priority { get; set; } = "";
    public decimal Confidence { get; set; }
    public string? ExpectedImpact { get; set; }
    public List<string> ImplementationSteps { get; set; } = new();
    public Dictionary<string, object> Parameters { get; set; } = new();
}

public class PatternMetadataDto
{
    public int Id { get; set; }
    public string? AlgorithmUsed { get; set; }
    public string? AlgorithmVersion { get; set; }
    public string? DataSources { get; set; }
    public int? AnalysisWindowDays { get; set; }
    public int? DataPointsAnalyzed { get; set; }
    public decimal? StatisticalSignificance { get; set; }
    public decimal? PValue { get; set; }
    public decimal? CrossValidationScore { get; set; }
    public string? QualityAssessment { get; set; }
    public string? ValidationMethod { get; set; }
    public long ProcessingTimeMs { get; set; }
    public decimal? MemoryUsageMB { get; set; }
    public DateTime CreatedAt { get; set; }

    public Dictionary<string, decimal> PerformanceMetrics { get; set; } = new();

    public Dictionary<string, object> FeatureEngineering { get; set; } = new();

    public Dictionary<string, object> ModelConfiguration { get; set; } = new();

    public Dictionary<string, object> DiscoverySettings { get; set; } = new();
}

/// <summary>
/// DTO for learning patterns
/// </summary>
public class LearningPatternDto
{
    public int Id { get; set; }
    public string LearningPatternId { get; set; } = "";
    public string PatternCategory { get; set; } = "";
    public string? PatternSubcategory { get; set; }
    public string? LearningObjective { get; set; }
    public decimal ExpectedImprovementScore { get; set; }
    public decimal ImprovementConfidence { get; set; }
    public decimal RiskLevel { get; set; }
    public int ImplementationComplexity { get; set; }
    public decimal? TimeToValueHours { get; set; }
    public int Priority { get; set; }
    public bool IsImplementationReady { get; set; }
    public bool IsApplied { get; set; }
    public DateTime? AppliedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsActive { get; set; }

    /// <summary>
    /// Pattern trigger conditions
    /// </summary>
    public List<PatternTriggerConditionDto> TriggerConditions { get; set; } = new();

    public List<PatternActionRecommendationDto> ActionRecommendations { get; set; } = new();

    public Dictionary<string, object> ResourceRequirements { get; set; } = new();

    public List<string> SuccessCriteria { get; set; } = new();

    public List<string> MonitoringMetrics { get; set; } = new();

    public List<string> RelatedPatterns { get; set; } = new();

    /// <summary>
    /// Application results (if applied)
    /// </summary>
    public Dictionary<string, object>? ApplicationResults { get; set; }
}

/// <summary>
/// DTO for pattern trigger conditions
/// </summary>
public class PatternTriggerConditionDto
{
    public string ConditionType { get; set; } = "";
    public string Field { get; set; } = "";
    public string Operator { get; set; } = "";
    public object Value { get; set; } = "";
    public string? LogicalOperator { get; set; }
    public decimal Weight { get; set; }
}

/// <summary>
/// DTO for pattern action recommendations
/// </summary>
public class PatternActionRecommendationDto
{
    public string ActionType { get; set; } = "";
    public string ActionName { get; set; } = "";
    public string Description { get; set; } = "";
    public Dictionary<string, object> Parameters { get; set; } = new();
    public decimal Priority { get; set; }
    public decimal ExpectedImpact { get; set; }
}