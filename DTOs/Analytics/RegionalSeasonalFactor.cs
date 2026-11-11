
namespace SailNexus.DTOs.Analytics;

public class RegionalSeasonalFactor
{
    public string Region { get; set; } = "";

    public List<string> PeakMonths { get; set; } = new();

    public decimal PriceMultiplier { get; set; }

    public string InventoryLevel { get; set; } = "";
}