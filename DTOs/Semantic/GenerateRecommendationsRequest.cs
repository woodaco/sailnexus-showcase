namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for generating semantic recommendations
/// </summary>
public class GenerateRecommendationsRequest
{
    public string? UserId { get; set; }
    public int? ScraperRunId { get; set; }
    public int? ScraperId { get; set; }
    public Dictionary<string, object>? UserPreferences { get; set; }
    public Dictionary<string, object>? Preferences { get; set; }
    public string? RecommendationType { get; set; }
    public string? AnalysisType { get; set; }
    public string? Context { get; set; }
    public int? MaxRecommendations { get; set; }
    public bool? IncludeReasoning { get; set; }
}