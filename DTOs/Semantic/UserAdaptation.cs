namespace SailNexus.DTOs.Semantic;

/// <summary>
/// User behavior adaptation
/// </summary>
public class UserAdaptation
{
    public string UserId { get; set; } = "";

    /// <summary>
    /// Behavior pattern identified
    /// </summary>
    public string BehaviorPattern { get; set; } = "";

    /// <summary>
    /// Adaptation applied to user preferences
    /// </summary>
    public string AdaptationApplied { get; set; } = "";

    /// <summary>
    /// Previous preference weights
    /// </summary>
    public Dictionary<string, decimal> PreviousWeights { get; set; } = new();

    /// <summary>
    /// Updated preference weights
    /// </summary>
    public Dictionary<string, decimal> UpdatedWeights { get; set; } = new();

    /// <summary>
    /// Confidence in this user adaptation
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Expected improvement in user experience
    /// </summary>
    public decimal ExpectedImprovement { get; set; }

    /// <summary>
    /// Learning triggers that caused this adaptation
    /// </summary>
    public List<string> LearningTriggers { get; set; } = new();
}