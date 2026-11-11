
namespace SailNexus.DTOs.Boats;

public class PreparationMilestone
{
    public string Milestone { get; set; } = "";

    public string DueDate { get; set; } = "";

    public List<string> Dependencies { get; set; } = new();

    public List<string> Deliverables { get; set; } = new();
}