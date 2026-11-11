namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for competitive threats
/// </summary>
public class CompetitiveThreatDto
{
    public string ThreatType { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Severity { get; set; }
    public decimal Probability { get; set; }
    public string Source { get; set; } = "";
    public List<string> MitigationStrategies { get; set; } = new();
}