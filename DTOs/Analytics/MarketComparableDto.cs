
namespace SailNexus.DTOs.Analytics;

public class MarketComparableDto
{
    public int Year { get; set; }

    public string Make { get; set; } = "";

    public string Model { get; set; } = "";

    public decimal Price { get; set; }

    public int DaysOnMarket { get; set; }

    public string Location { get; set; } = "";

    public string Condition { get; set; } = "";

    public decimal PricePerFoot { get; set; }

    public List<ComparableAdjustmentDto> AdjustmentFactors { get; set; } = new();

    public decimal AdjustedPrice { get; set; }
}