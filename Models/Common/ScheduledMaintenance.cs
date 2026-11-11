namespace SailNexus.Models.Common;

public class ScheduledMaintenance
{
    public string ItemName { get; set; } = "";
    public DateTime DueDate { get; set; }
    public string Priority { get; set; } = "";
    public decimal EstimatedCost { get; set; }
    public string Description { get; set; } = "";
}
