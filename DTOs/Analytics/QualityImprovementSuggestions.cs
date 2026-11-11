namespace SailNexus.DTOs.Analytics;

public class QualityImprovementSuggestions
{
    public List<ImprovementSuggestion> Suggestions { get; set; } = new();
    public double PotentialScoreImprovement { get; set; }
    public Dictionary<string, double> FieldImprovementPotential { get; set; } = new();
    public List<string> QuickWins { get; set; } = new();
    public List<string> LongTermImprovements { get; set; } = new();
    public Dictionary<string, int> EffortEstimates { get; set; } = new();
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}

public class ImprovementSuggestion
{
    public string SuggestionId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string Category { get; set; } = "";
    public string Priority { get; set; } = "";
    public double Impact { get; set; }
    public int EffortLevel { get; set; } // 1-5 scale
    public List<string> Steps { get; set; } = new();
    public Dictionary<string, object> Metadata { get; set; } = new();
}