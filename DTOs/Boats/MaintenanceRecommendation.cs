namespace SailNexus.DTOs.Boats;

public class MaintenanceRecommendation
{
    public string Category { get; set; } = "";
    public string Priority { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal EstimatedCost { get; set; }
    public string Frequency { get; set; } = "";
    public string Urgency { get; set; } = "";
    public List<string> RequiredParts { get; set; } = new();
    public string Skills { get; set; } = "";
    public int EstimatedHours { get; set; }
}