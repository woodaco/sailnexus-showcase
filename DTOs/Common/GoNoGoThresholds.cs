
namespace SailNexus.DTOs.Common;

public class GoNoGoThresholds
{
    public int MinimumAuthenticityScore { get; set; }

    public string MaximumRiskLevel { get; set; } = "";

    public List<string> DealBreakers { get; set; } = new();

    public List<string> RequiresAdditionalVerification { get; set; } = new();
}