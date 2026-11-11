
namespace SailNexus.DTOs.Boats;

public class SearchTimeline
{
    public string Timeframe { get; set; } = "";

    public string Flexibility { get; set; } = "";

    public List<string> SeasonalConsiderations { get; set; } = new();

    public List<string> Deadlines { get; set; } = new();
}