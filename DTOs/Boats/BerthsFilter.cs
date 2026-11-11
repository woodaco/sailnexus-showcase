
namespace SailNexus.DTOs.Boats;

public class BerthsFilter
{
    public int? Minimum { get; set; }

    public int? Maximum { get; set; }

    public int? Exact { get; set; }

    public string Flexibility { get; set; } = "";
}