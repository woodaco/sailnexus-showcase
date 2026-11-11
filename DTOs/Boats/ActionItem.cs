namespace SailNexus.DTOs.Boats;

public class ActionItem
{
    public string Description { get; set; } = "";
    public string Priority { get; set; } = ""; // low, medium, high, critical
    public string Category { get; set; } = ""; // inspection, negotiation, research, timing
    public DateTime? Deadline { get; set; }
    public string Action { get; set; } = "";
    public decimal? EstimatedCost { get; set; }
    public string TimeFrame { get; set; } = "";
}