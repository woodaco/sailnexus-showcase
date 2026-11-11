namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Learning session data
/// </summary>
public class SessionData
{
    public string SessionId { get; set; } = "";

    /// <summary>
    /// User identifier for the session
    /// </summary>
    public string UserId { get; set; } = "";

    /// <summary>
    /// Session start time
    /// </summary>
    public DateTime SessionStart { get; set; }

    public int SessionDurationMinutes { get; set; }

    /// <summary>
    /// User actions during session
    /// </summary>
    public List<UserAction> UserActions { get; set; } = new();

    /// <summary>
    /// Context data for the session
    /// </summary>
    public Dictionary<string, string> ContextData { get; set; } = new();

    /// <summary>
    /// Behavioral patterns observed
    /// </summary>
    public List<string> ObservedPatterns { get; set; } = new();

    public List<LearningSignal> LearningSignals { get; set; } = new();
}