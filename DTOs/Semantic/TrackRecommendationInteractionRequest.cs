namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for tracking recommendation interactions
/// </summary>
public class TrackRecommendationInteractionRequest
{
    public int RecommendationItemId { get; set; }
    public string InteractionType { get; set; } = "";
    public Dictionary<string, object>? Metadata { get; set; }
}