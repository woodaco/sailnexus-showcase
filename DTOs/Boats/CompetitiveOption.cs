
namespace SailNexus.DTOs.Boats;

public class CompetitiveOption
{
    public string Description { get; set; } = "";

    public decimal PriceComparison { get; set; }

    public List<string> Advantages { get; set; } = new();

    public List<string> Disadvantages { get; set; } = new();

    public string Credibility { get; set; } = "";
}