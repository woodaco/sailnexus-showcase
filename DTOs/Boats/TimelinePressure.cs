
namespace SailNexus.DTOs.Boats;

public class TimelinePressure
{
    public string PressureType { get; set; } = "";

    public string Effectiveness { get; set; } = "";

    public List<string> Risks { get; set; } = new();

    public string Implementation { get; set; } = "";
}