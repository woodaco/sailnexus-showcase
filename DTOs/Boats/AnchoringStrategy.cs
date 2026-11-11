
namespace SailNexus.DTOs.Boats;

public class AnchoringStrategy
{
    public decimal AnchorPoint { get; set; }

    public string Justification { get; set; } = "";

    public string Presentation { get; set; } = "";

    public List<decimal> CounterAnchors { get; set; } = new();
}