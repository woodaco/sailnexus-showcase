namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Learning signal from user behavior
/// </summary>
public class LearningSignal
{
    /// <summary>
    /// Signal type (preference, intent, satisfaction)
    /// </summary>
    public string SignalType { get; set; } = "";

    /// <summary>
    /// Signal strength/confidence
    /// </summary>
    public decimal Strength { get; set; }

    /// <summary>
    /// Signal source action
    /// </summary>
    public string Source { get; set; } = "";

    /// <summary>
    /// Inferred meaning from signal
    /// </summary>
    public string InferredMeaning { get; set; } = "";

    /// <summary>
    /// Learning weight to apply
    /// </summary>
    public decimal LearningWeight { get; set; }

    /// <summary>
    /// Signal metadata
    /// </summary>
    public Dictionary<string, string> Metadata { get; set; } = new();
}