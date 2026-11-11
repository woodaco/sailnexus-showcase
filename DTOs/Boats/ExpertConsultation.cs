
namespace SailNexus.DTOs.Boats;

public class ExpertConsultation
{
    public string ExpertType { get; set; } = "";

    public string Purpose { get; set; } = "";

    public List<string> Questions { get; set; } = new();

    public string Timing { get; set; } = "";

    public decimal EstimatedCost { get; set; }
}