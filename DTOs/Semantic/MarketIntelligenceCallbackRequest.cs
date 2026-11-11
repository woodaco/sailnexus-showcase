namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for market intelligence callback from Python service
/// </summary>
public class MarketIntelligenceCallbackRequest
{
    public int RunId { get; set; }
    public int ScraperId { get; set; }
    public IntelligenceResults IntelligenceResults { get; set; } = new();
    public string Timestamp { get; set; } = "";
}