namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for learning feedback callback from Python service
/// </summary>
public class LearningFeedbackCallbackRequest
{
    public int RunId { get; set; }
    public int ScraperId { get; set; }
    public AdaptationsResults Adaptations { get; set; } = new();
    public string Timestamp { get; set; } = "";
}