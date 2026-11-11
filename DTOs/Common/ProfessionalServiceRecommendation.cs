
namespace SailNexus.DTOs.Common;

public class ProfessionalServiceRecommendation
{
    public string ServiceType { get; set; } = "";

    public string Purpose { get; set; } = "";

    public string When { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public List<string> Qualifications { get; set; } = new();

    public string ExpectedValue { get; set; } = "";
}