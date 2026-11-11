
namespace SailNexus.DTOs.Common;

public class VerificationStep
{
    public string Step { get; set; } = "";

    public string Purpose { get; set; } = "";

    public string Method { get; set; } = "";

    public string Priority { get; set; } = "";

    public decimal EstimatedCost { get; set; }

    public string TimeRequired { get; set; } = "";

    public string ExpectedOutcome { get; set; } = "";
}