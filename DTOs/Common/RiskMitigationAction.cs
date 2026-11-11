
namespace SailNexus.DTOs.Common;

public class RiskMitigationAction
{
    public string Action { get; set; } = "";

    public string RiskAddressed { get; set; } = "";

    public string Implementation { get; set; } = "";

    public decimal Cost { get; set; }

    public string Effectiveness { get; set; } = "";
}