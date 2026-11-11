namespace SailNexus.DTOs.Scrapers;

public class PipelineRunStatusRequest
{
    public string? PythonRunId { get; set; }
    public string? Status { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public int FixturesCaptured { get; set; }
    public int ListingsExtracted { get; set; }
    public int ModelsExtracted { get; set; }
    public string? CurrentFixture { get; set; }
    public string? ErrorMessage { get; set; }
    public int? DurationMs { get; set; }
    public string? TriggeredBy { get; set; }

    // Real-time LLM streaming observability (ephemeral, not persisted)
    public string? StreamPhase { get; set; }
    public int StreamThinkingTokens { get; set; }
    public int StreamOutputTokens { get; set; }
    public string? StreamSpeed { get; set; }
    public string? StreamElapsed { get; set; }
}
