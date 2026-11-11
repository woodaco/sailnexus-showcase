namespace SailNexus.DTOs.Boats;

public class PersonalizationScore
{
    public decimal Score { get; set; } // 0-100
    public int DataPoints { get; set; }
    public List<string> ImprovementSuggestions { get; set; } = new();
    public bool IsNewUser { get; set; }
    public bool HasExplicitPreferences { get; set; }
    public bool HasBehavioralData { get; set; }
    public int InteractionCount { get; set; }
    public decimal PreferenceCompleteness { get; set; }
}