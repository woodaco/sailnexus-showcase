using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Session data used for adaptive learning
/// </summary>
public class LearningSessionDataDto
{
    [Key]
    public int Id { get; set; }

    public string SessionId { get; set; } = "";

    /// <summary>
    /// User actions performed during the session
    /// </summary>
    public List<string> UserActions { get; set; } = new();

    /// <summary>
    /// System responses during the session
    /// </summary>
    public List<string> SystemResponses { get; set; } = new();

    /// <summary>
    /// Success/failure indicators for actions
    /// </summary>
    public Dictionary<string, bool> ActionOutcomes { get; set; } = new();

    /// <summary>
    /// Timing information for actions (milliseconds)
    /// </summary>
    public Dictionary<string, long> ActionTimings { get; set; } = new();

    /// <summary>
    /// Context information at the time of the session
    /// </summary>
    public Dictionary<string, string> ContextData { get; set; } = new();

    /// <summary>
    /// Performance indicators during the session
    /// </summary>
    public Dictionary<string, decimal> PerformanceIndicators { get; set; } = new();

    /// <summary>
    /// Errors encountered during the session
    /// </summary>
    public List<string> ErrorsEncountered { get; set; } = new();

    /// <summary>
    /// User feedback provided
    /// </summary>
    public List<string> UserFeedback { get; set; } = new();

    /// <summary>
    /// Configuration changes made during the session
    /// </summary>
    public List<string> ConfigurationChanges { get; set; } = new();

    public DateTime SessionStartTime { get; set; }

    public DateTime SessionEndTime { get; set; }

    public long SessionDurationMs { get; set; }

    /// <summary>
    /// When this session data was recorded
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}