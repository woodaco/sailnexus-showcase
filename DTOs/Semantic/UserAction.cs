namespace SailNexus.DTOs.Semantic;

/// <summary>
/// User action in session
/// </summary>
public class UserAction
{
    /// <summary>
    /// Action type (search, view, like, etc.)
    /// </summary>
    public string ActionType { get; set; } = "";

    /// <summary>
    /// Action timestamp
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Action details/parameters
    /// </summary>
    public Dictionary<string, string> ActionDetails { get; set; } = new();

    /// <summary>
    /// Target object (listing ID, search query, etc.)
    /// </summary>
    public string Target { get; set; } = "";

    /// <summary>
    /// Duration of action in seconds
    /// </summary>
    public int DurationSeconds { get; set; }

    /// <summary>
    /// Quality score for this action
    /// </summary>
    public decimal QualityScore { get; set; }
}