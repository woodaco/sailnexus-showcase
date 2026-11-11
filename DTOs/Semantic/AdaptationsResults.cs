namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed adaptive learning results from Python service callbacks
/// </summary>
public class AdaptationsResults
{
    public string LearningEventId { get; set; } = "";

    /// <summary>
    /// Whether the adaptive learning completed successfully
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Overall learning confidence score
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Total processing time for learning adaptation
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    public AdaptationsData Adaptations { get; set; } = new();

    /// <summary>
    /// Error information if adaptation failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp when the adaptations were generated
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}