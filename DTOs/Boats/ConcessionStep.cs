
namespace SailNexus.DTOs.Boats;

public class ConcessionStep
{
    public int StepNumber { get; set; }

    public decimal PricePoint { get; set; }

    public string ConcessionReason { get; set; } = "";

    public List<string> Conditions { get; set; } = new();

    public string ExpectedResponse { get; set; } = "";
}