namespace SailNexus.DTOs.Scrapers;

public class ExtractionPipelineCaptureListDto
{
    public int Id { get; set; }
    public int? ScraperRunId { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DateTime CapturedAt { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public bool ExtractionSuccess { get; set; }
    public string FinalStage { get; set; } = string.Empty;
    public double TotalDurationMs { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public int StepCount { get; set; }
    public int FailedStepCount { get; set; }
    public bool HasVisualCapture { get; set; }
    public int AppliedLearningRulesCount { get; set; }
}

/// <summary>
/// Full DTO for extraction pipeline capture with all steps
/// </summary>
public class ExtractionPipelineCaptureDto
{
    public int Id { get; set; }
    public int? ScraperRunId { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = string.Empty;
    public DateTime CapturedAt { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public bool ExtractionSuccess { get; set; }
    public string FinalStage { get; set; } = string.Empty;
    public double TotalDurationMs { get; set; }
    public string? OverallError { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public Dictionary<string, object>? ExtractedData { get; set; }
    public DateTime? LastReplayedAt { get; set; }
    public Dictionary<string, object>? ReplayResult { get; set; }
    public bool? ReplayImproved { get; set; }
    public bool? ReplayRegressed { get; set; }
    public bool HasVisualCapture { get; set; }
    public List<ExtractionPipelineStepDto> Steps { get; set; } = new();
    public List<AppliedLearningRuleDto> AppliedLearningRules { get; set; } = new();
    public int AppliedLearningRulesCount { get; set; }

    // Frontier metadata — surfaced in the moderator review panel so the
    // human sees WHY this URL was chosen by the crawler.
    public double? FrontierScore { get; set; }
    public string? FrontierCategory { get; set; }
    public string? FrontierScoreTier { get; set; }
    public string? FrontierTemplateHash { get; set; }
}

public class ExtractionPipelineStepDto
{
    public int Id { get; set; }
    public int CaptureId { get; set; }
    public int StepNumber { get; set; }
    public string StageName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public double DurationMs { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }

    // Input/Output data (stored as objects after JSON deserialization)
    public object? InputData { get; set; }
    public object? OutputData { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }

    // Quick filtering fields
    public string? Decision { get; set; }
    public int? FieldCount { get; set; }
    public int? ErrorCount { get; set; }
    public int? WarningCount { get; set; }

    // LLM-specific fields
    public string? LlmModel { get; set; }
    public int? TokenCount { get; set; }
    public string? RepairMethodUsed { get; set; }
    public List<string>? RepairNotes { get; set; }

    // Validation-specific fields
    public List<string>? ValidationErrors { get; set; }
    public List<string>? ValidationWarnings { get; set; }

    // Quality scores
    public double? CompletenessScore { get; set; }
    public double? SemanticRelevanceScore { get; set; }
    public double? SchemaComplianceScore { get; set; }
    public double? ContentAccuracyScore { get; set; }
    public double? ExtractionConfidenceScore { get; set; }
}

/// <summary>
/// DTO for an applied learning rule during extraction
/// </summary>
public class AppliedLearningRuleDto
{
    /// <summary>
    /// Unique identifier of the learning rule
    /// </summary>
    public string RuleId { get; set; } = string.Empty;

    public string RuleName { get; set; } = string.Empty;

    /// <summary>
    /// Type of rule (extraction, navigation, validation, etc.)
    /// </summary>
    public string RuleType { get; set; } = string.Empty;

    public string? RuleCategory { get; set; }

    /// <summary>
    /// Description of what this rule does
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Confidence score of the rule (0.0 - 1.0)
    /// </summary>
    public double ConfidenceScore { get; set; }

    /// <summary>
    /// Impact score of applying this rule (0.0 - 1.0)
    /// </summary>
    public double ImpactScore { get; set; }

    /// <summary>
    /// Whether the rule was successfully applied
    /// </summary>
    public bool WasSuccessful { get; set; }

    /// <summary>
    /// Effect or outcome of applying the rule
    /// </summary>
    public string? Effect { get; set; }

    /// <summary>
    /// Stage at which the rule was applied
    /// </summary>
    public string? AppliedAtStage { get; set; }
}

/// <summary>
/// Request to create a new pipeline capture (from Python service callback)
/// </summary>
public class CreateExtractionPipelineCaptureRequest
{
    public int? ScraperRunId { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public bool ExtractionSuccess { get; set; }
    public string FinalStage { get; set; } = string.Empty;
    public double TotalDurationMs { get; set; }
    public string? OverallError { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public Dictionary<string, object>? ExtractedData { get; set; }
    public List<CreateExtractionPipelineStepRequest> Steps { get; set; } = new();
    public List<AppliedLearningRuleDto>? AppliedLearningRules { get; set; }

    // Frontier metadata — present when the capture came from a frontier-driven
    // crawl. Null for fixture re-extractions and manual single-URL scrapes.
    public double? FrontierScore { get; set; }
    public string? FrontierCategory { get; set; }
    public string? FrontierScoreTier { get; set; }
    public string? FrontierTemplateHash { get; set; }
}

/// <summary>
/// Request to create a pipeline step
/// </summary>
public class CreateExtractionPipelineStepRequest
{
    public int StepNumber { get; set; }
    public string StageName { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public double DurationMs { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public object? InputData { get; set; }
    public object? OutputData { get; set; }
    public Dictionary<string, object>? Metadata { get; set; }
    public string? Decision { get; set; }
    public int? FieldCount { get; set; }
    public int? ErrorCount { get; set; }
    public int? WarningCount { get; set; }
    public string? LlmModel { get; set; }
    public int? TokenCount { get; set; }
    public string? RepairMethodUsed { get; set; }
    public List<string>? RepairNotes { get; set; }
    public List<string>? ValidationErrors { get; set; }
    public List<string>? ValidationWarnings { get; set; }
    public double? CompletenessScore { get; set; }
    public double? SemanticRelevanceScore { get; set; }
    public double? SchemaComplianceScore { get; set; }
    public double? ContentAccuracyScore { get; set; }
    public double? ExtractionConfidenceScore { get; set; }
}

/// <summary>
/// Filter request for listing captures
/// </summary>
public class ExtractionCaptureFilterRequest
{
    public int? ScraperRunId { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public string? Domain { get; set; }
    public bool? ExtractionSuccess { get; set; }
    public string? QualityLevel { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SortBy { get; set; } = "CapturedAt";
    public bool SortDescending { get; set; } = true;
}

/// <summary>
/// Aggregate statistics for extractions
/// </summary>
public class ExtractionCaptureStatsDto
{
    public int TotalCaptures { get; set; }
    public int SuccessfulCaptures { get; set; }
    public int FailedCaptures { get; set; }
    public double SuccessRate { get; set; }
    public double AverageDurationMs { get; set; }
    public double AverageQualityScore { get; set; }
    public Dictionary<string, int> CapturesByDomain { get; set; } = new();
    public Dictionary<string, int> CapturesByQualityLevel { get; set; } = new();
    public Dictionary<string, int> FailuresByStage { get; set; } = new();
    public Dictionary<string, int> RepairMethodsUsed { get; set; } = new();
    public int CapturesLast24Hours { get; set; }
    public int CapturesLastWeek { get; set; }
}

/// <summary>
/// Comparison between two captures
/// </summary>
public class ExtractionCaptureComparisonDto
{
    public ExtractionPipelineCaptureDto Original { get; set; } = null!;
    public ExtractionPipelineCaptureDto Comparison { get; set; } = null!;
    public bool SameSourceUrl { get; set; }
    public bool SameExtractionSuccess { get; set; }
    public double QualityDifference { get; set; }
    public double DurationDifference { get; set; }
    public List<FieldDifferenceDto> FieldDifferences { get; set; } = new();
    public List<StepDifferenceDto> StepDifferences { get; set; } = new();
}

/// <summary>
/// Difference in extracted field values
/// </summary>
public class FieldDifferenceDto
{
    public string FieldName { get; set; } = string.Empty;
    public object? OriginalValue { get; set; }
    public object? ComparisonValue { get; set; }
    public string DifferenceType { get; set; } = string.Empty; // Added, Removed, Changed
}

/// <summary>
/// Difference in pipeline steps
/// </summary>
public class StepDifferenceDto
{
    public string StageName { get; set; } = string.Empty;
    public bool OriginalSuccess { get; set; }
    public bool ComparisonSuccess { get; set; }
    public double DurationDifference { get; set; }
    public string? OriginalMethod { get; set; }
    public string? ComparisonMethod { get; set; }
}

/// <summary>
/// Request for replaying a capture
/// </summary>
public class ReplayCaptureRequest
{
    public int CaptureId { get; set; }
    public int? FromStepNumber { get; set; }
    public bool FullReplay { get; set; } = true;
}

/// <summary>
/// Result of replaying a capture
/// </summary>
public class ReplayCaptureResultDto
{
    public int OriginalCaptureId { get; set; }
    public DateTime ReplayedAt { get; set; }
    public bool Improved { get; set; }
    public bool Regressed { get; set; }
    public bool NoChange { get; set; }
    public ExtractionPipelineCaptureDto? ReplayCapture { get; set; }
    public ExtractionCaptureComparisonDto? Comparison { get; set; }
}
