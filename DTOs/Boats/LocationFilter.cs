
namespace SailNexus.DTOs.Boats;

public class LocationFilter
{
    public string Type { get; set; } = ""; // Country, State, City, Region

    public string Value { get; set; } = "";

    public int? Radius { get; set; }

    public string Priority { get; set; } = "";
}