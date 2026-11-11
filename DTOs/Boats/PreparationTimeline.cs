
namespace SailNexus.DTOs.Boats;

public class PreparationTimeline
{
    public string TotalTimeNeeded { get; set; } = "";

    public List<PreparationMilestone> Milestones { get; set; } = new();

    public List<string> CriticalPath { get; set; } = new();
}