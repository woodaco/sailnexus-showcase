namespace SailNexus.DTOs.Python;

/// <summary>
/// Strict contract for Python-initiated writes of <see cref="Models.SemanticIntelligence.SemanticAnalysisResult"/>
/// rows. Wire format is PascalCase; validation lives in
/// <see cref="Validators.Python.SemanticAnalysisWriteRequestValidator"/>.
/// </summary>
public class SemanticAnalysisWriteRequest
{
    public string SchemaVersion { get; set; } = "v1";
    public string SegmentKey { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public DateTime AnalyzedAt { get; set; }
    public string InsightsSummary { get; set; } = string.Empty;
    public decimal ConfidenceScore { get; set; }
    public List<string> ComponentsUsed { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public bool Success { get; set; } = true;
}
