
namespace SailNexus.DTOs.Boats;

public class ConcessionRequest
{
    public string Type { get; set; } = "";

    public string Description { get; set; } = "";

    public decimal EstimatedValue { get; set; }

    public string Priority { get; set; } = "";

    public List<string> AlternativeOptions { get; set; } = new();

    public string Justification { get; set; } = "";
}