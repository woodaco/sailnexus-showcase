namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for strategic recommendations
/// </summary>
public class StrategicRecommendationDto
{
    public string RecommendationType { get; set; } = "";
    public string Recommendation { get; set; } = "";
    public string Priority { get; set; } = "";
    public decimal ImpactScore { get; set; }
    public string Rationale { get; set; } = "";
    public List<string> ActionSteps { get; set; } = new();
}