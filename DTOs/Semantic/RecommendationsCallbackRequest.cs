namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for recommendations callback from Python service
/// </summary>
public class RecommendationsCallbackRequest
{
    public int RunId { get; set; }
    public int ScraperId { get; set; }
    public RecommendationsResults Recommendations { get; set; } = new();
    public string Timestamp { get; set; } = "";
}