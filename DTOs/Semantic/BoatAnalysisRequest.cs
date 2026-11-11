namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for semantic analysis
/// </summary>
public class BoatAnalysisRequest
{
    public int ScraperRunId { get; set; }
    public int ScraperId { get; set; }
    public List<Dictionary<string, object>> ContentItems { get; set; } = new();
    public Dictionary<string, object>? Configuration { get; set; }
}