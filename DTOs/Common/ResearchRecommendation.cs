
namespace SailNexus.DTOs.Common;

public class ResearchRecommendation
{
    public string ResearchType { get; set; } = "";

    public List<string> Sources { get; set; } = new();

    public string Purpose { get; set; } = "";

    public string Priority { get; set; } = "";

    public List<string> ExpectedFindings { get; set; } = new();
}