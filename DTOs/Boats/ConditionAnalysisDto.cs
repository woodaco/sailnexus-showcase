namespace SailNexus.DTOs.Boats;

public class ConditionAnalysisDto
{
    public decimal Overall { get; set; }
    public decimal Hull { get; set; }
    public decimal Deck { get; set; }
    public decimal Rigging { get; set; }
    public decimal Engine { get; set; }
    public decimal Interior { get; set; }
    public decimal Electronics { get; set; }
    public decimal Sails { get; set; }
    public List<string> Notes { get; set; } = new();
    public string? LastSurvey { get; set; }
    public string MaintenanceLevel { get; set; } = "medium"; // low, medium, high
}