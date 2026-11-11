
namespace SailNexus.DTOs.Boats;

public class PriceJustification
{
    public string Reason { get; set; } = "";

    public string EvidenceType { get; set; } = "";

    public decimal PriceImpact { get; set; }

    public string Strength { get; set; } = "";

    public List<string> Documentation { get; set; } = new();
}