namespace SailNexus.DTOs.Semantic;

public class PersonalizedRecommendationsRequest
{
    public string UserId { get; set; } = "";
    public RecommendationPreferencesDto Preferences { get; set; } = new();
    public int MaxRecommendations { get; set; } = 10;
}