namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for semantic analysis callback from Python service
/// </summary>
public class SemanticAnalysisCallbackRequest
{
    public int RunId { get; set; }
    public int ScraperId { get; set; }
    public AnalysisResults AnalysisResults { get; set; } = new();
    public string Timestamp { get; set; } = "";
    public bool? Success { get; set; } = true;
    public string? ErrorMessage { get; set; }
}