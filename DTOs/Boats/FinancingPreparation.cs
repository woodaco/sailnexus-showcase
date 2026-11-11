
namespace SailNexus.DTOs.Boats;

public class FinancingPreparation
{
    public List<string> FinancingOptions { get; set; } = new();

    public string PreApprovalStatus { get; set; } = "";

    public bool DownPaymentReady { get; set; }

    public List<string> Contingencies { get; set; } = new();

    public string NegotiationLeverage { get; set; } = "";
}