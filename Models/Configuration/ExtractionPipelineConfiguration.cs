namespace SailNexus.Models.Configuration;

/// <summary>
/// Single-row configuration for the LLM-driven extraction pipeline.
/// Replaces the hard-coded constants previously in
/// scraper_service/extraction_pipeline/truncation.py so operators can
/// retune token budgets + auto-approval thresholds without a redeploy.
/// </summary>
public sealed class ExtractionPipelineConfiguration
{
    public int Id { get; set; } = 1;
    public int ContextTokenBudget { get; set; } = 15000;
    public int OutputTokenBudget { get; set; } = 4000;
    public int PromptReservationTokens { get; set; } = 1000;
    public int MaxListingsPerExtraction { get; set; } = 50;
    public decimal QualityScoreAutoApprove { get; set; } = 0.9m;
    public decimal ConfidenceScoreAutoApprove { get; set; } = 0.85m;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
