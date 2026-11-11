using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.ModelLab;

/// <summary>Source reference for a Model Lab run.</summary>
public class ModelLabSourceRefDto
{
    /// <summary>"capture" or "fixture".</summary>
    [Required]
    public string SourceType { get; set; } = default!;
    public int? CaptureId { get; set; }
    public string? FixtureKey { get; set; }
    public string TemplateKey { get; set; } = "boat_listing";
}

/// <summary>One model slot in a Model Lab request.</summary>
public class ModelLabModelRefDto
{
    [Required]
    public int ProviderId { get; set; }
    [Required]
    public string ModelId { get; set; } = default!;
    public int? ServerId { get; set; }
    public string? Label { get; set; }
}

public class ModelLabRunRequestDto
{
    [Required]
    public ModelLabSourceRefDto Source { get; set; } = default!;
    [Required]
    public List<ModelLabModelRefDto> Models { get; set; } = new();
    public Dictionary<string, object>? GroundTruth { get; set; }
    public string? Notes { get; set; }
    public int? BatchId { get; set; }
}

public class ModelLabRunStartResponseDto
{
    public int RunId { get; set; }
    public string RunGuid { get; set; } = default!;
    public string Status { get; set; } = "running";
    public string Message { get; set; } = default!;
}

public class FieldScoreDto
{
    public string FieldName { get; set; } = default!;
    public object? ExtractedValue { get; set; }
    public object? ExpectedValue { get; set; }
    public bool Matched { get; set; }
    public bool IsCritical { get; set; }
    public double? ToleranceUsed { get; set; }
    public string ComparisonMode { get; set; } = default!;
}

public class ModelLabTelemetryDto
{
    public string? ModelUsed { get; set; }
    public string? ServerUrl { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? LatencyMs { get; set; }
    public int? LlmLatencyMs { get; set; }
    public int? QueueWaitMs { get; set; }
    public decimal? EstimatedCostUsd { get; set; }
    public Dictionary<string, object>? BudgetSnapshot { get; set; }
}

public class ModelLabAggregateScoreDto
{
    public int FieldsChecked { get; set; }
    public int FieldsPassed { get; set; }
    public int FieldsFailed { get; set; }
    public int CriticalFailures { get; set; }
    public int CriticalTotal { get; set; }
    public decimal CriticalMatchPct { get; set; }
    public decimal TotalMatchPct { get; set; }
    public decimal WeightedAccuracyPct { get; set; }
    public decimal CompletenessPct { get; set; }
    public bool JsonValidity { get; set; }
}

public class ModelLabResultDto
{
    public int Id { get; set; }
    public int? ProviderId { get; set; }
    public int? ServerId { get; set; }
    public string ModelId { get; set; } = default!;
    public string? Label { get; set; }
    public int Ordinal { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? ErrorKind { get; set; }
    public Dictionary<string, object?>? ExtractedData { get; set; }
    public List<FieldScoreDto> FieldScores { get; set; } = new();
    public ModelLabAggregateScoreDto? AggregateScore { get; set; }
    public ModelLabTelemetryDto? Telemetry { get; set; }
    public decimal? QualityScore { get; set; }
}

public class ModelLabRunDto
{
    public int Id { get; set; }
    public string RunGuid { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public string? CreatedByUserId { get; set; }
    public string SourceType { get; set; } = default!;
    public int? DomReplayCaptureId { get; set; }
    public string? FixtureKey { get; set; }
    public string TemplateKey { get; set; } = default!;
    public string? SourceUrl { get; set; }
    public string? SourceHash { get; set; }
    public Dictionary<string, object?>? GroundTruth { get; set; }
    public string Status { get; set; } = default!;
    public int? DurationMs { get; set; }
    public string? Notes { get; set; }
    public List<string> Warnings { get; set; } = new();
    public Dictionary<string, string>? Winners { get; set; }
    public List<ModelLabResultDto> Results { get; set; } = new();
    public int? BatchId { get; set; }
}

public class ModelLabRunListDto
{
    public int Id { get; set; }
    public string RunGuid { get; set; } = default!;
    public DateTime CreatedAt { get; set; }
    public string SourceType { get; set; } = default!;
    public string? SourceLabel { get; set; }
    public string TemplateKey { get; set; } = default!;
    public string Status { get; set; } = default!;
    public int? DurationMs { get; set; }
    public int ModelCount { get; set; }
    public decimal? BestAccuracyPct { get; set; }
    public string? BestModelId { get; set; }
}

public class ModelLabLeaderboardRowDto
{
    public string ModelId { get; set; } = default!;
    public int? ProviderId { get; set; }
    public string? ProviderName { get; set; }
    public int RunCount { get; set; }
    public decimal AvgAccuracyPct { get; set; }
    public decimal AvgCriticalAccuracyPct { get; set; }
    public decimal AvgCompletenessPct { get; set; }
    public decimal AvgLatencyMs { get; set; }
    public decimal AvgCostUsd { get; set; }
    public decimal WeightedScore { get; set; }
}

public class ModelLabSourceCaptureDto
{
    public int CaptureId { get; set; }
    public string? Url { get; set; }
    public string? Domain { get; set; }
    public string? PageTitle { get; set; }
    public DateTime CapturedAt { get; set; }
    public string? ThumbnailBase64 { get; set; }
    public int SizeBytes { get; set; }
    public bool HasPromotedFixture { get; set; }
}

public class ModelLabSourceFixtureDto
{
    public string Site { get; set; } = default!;
    public string Name { get; set; } = default!;
    public string Key { get; set; } = default!;  // "site/name"
    public string? Url { get; set; }
    public bool HasGroundTruth { get; set; }
    public string? Notes { get; set; }
}

public class ModelLabModelOptionDto
{
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = default!;
    public string ProviderType { get; set; } = default!; // Local | OpenAI | Anthropic | ...
    public int? ServerId { get; set; }
    public string? ServerName { get; set; }
    public string? ModelTag { get; set; }  // per-server override (Gap 4)
    public string ModelId { get; set; } = default!;
    public string? DisplayName { get; set; }
    public int? ContextWindow { get; set; }
    public decimal? InputCostPer1k { get; set; }
    public decimal? OutputCostPer1k { get; set; }
    public List<string> Capabilities { get; set; } = new(); // text, vision, json, tools
}

/// <summary>
/// Python → .NET callback payload. Mirrors the JSON that
/// extract_fixtures.py writes to ``model_lab_&lt;run_id&gt;.json`` and
/// POSTs to ``/api/model-lab/runs/callback``.
/// </summary>
public class ModelLabReportCallbackDto
{
    public string RunId { get; set; } = default!;  // run_guid
    public string? GeneratedAt { get; set; }
    public ModelLabReportSourceDto? Source { get; set; }
    public bool GroundTruthPresent { get; set; }
    public Dictionary<string, object?>? GroundTruth { get; set; }
    public List<ModelLabReportResultDto> Results { get; set; } = new();
    public Dictionary<string, string>? Winners { get; set; }
    public List<string> Warnings { get; set; } = new();
}

public class ModelLabReportSourceDto
{
    public string Type { get; set; } = default!;
    public string? Ref { get; set; }
    public string? Url { get; set; }
    public string? Label { get; set; }
    public string? TemplateKey { get; set; }
}

public class ModelLabBatchRequestDto
{
    [Required]
    public List<string> FixtureKeys { get; set; } = new();
    [Required]
    public List<ModelLabModelRefDto> Models { get; set; } = new();
    public string TemplateKey { get; set; } = "boat_listing";
    public string? Notes { get; set; }
}

public class ModelLabBatchStartResponseDto
{
    public int BatchId { get; set; }
    public int TotalRuns { get; set; }
    public List<int> RunIds { get; set; } = new();
    public string Message { get; set; } = default!;
}

public class ModelLabBatchCellDto
{
    public string FixtureKey { get; set; } = default!;
    public string ModelId { get; set; } = default!;
    public int? RunId { get; set; }
    public int? ResultId { get; set; }
    public string Status { get; set; } = default!;
    public decimal? WeightedAccuracyPct { get; set; }
    public decimal? CriticalAccuracyPct { get; set; }
    public decimal? CompletenessPct { get; set; }
    public int? LatencyMs { get; set; }
    public decimal? CostUsd { get; set; }
}

public class ModelLabBatchDto
{
    public int BatchId { get; set; }
    public DateTime CreatedAt { get; set; }
    public string TemplateKey { get; set; } = default!;
    public List<string> FixtureKeys { get; set; } = new();
    public List<string> ModelIds { get; set; } = new();
    public List<ModelLabBatchCellDto> Cells { get; set; } = new();
    public int CompletedRuns { get; set; }
    public int TotalRuns { get; set; }
}

public class ModelLabReportResultDto
{
    public string ModelId { get; set; } = default!;
    public int? ProviderId { get; set; }
    public int? ServerId { get; set; }
    public string? Label { get; set; }
    public bool Success { get; set; }
    public string? Error { get; set; }
    public string? ErrorKind { get; set; }
    public Dictionary<string, object?>? ExtractedData { get; set; }
    public ModelLabAggregateScoreDto? AggregateScore { get; set; }
    public ModelLabTelemetryDto? Telemetry { get; set; }
    public decimal? QualityScore { get; set; }
    public Dictionary<string, object?>? RawLlmResponse { get; set; }
    public List<FieldScoreDto>? FieldScores { get; set; }
}
