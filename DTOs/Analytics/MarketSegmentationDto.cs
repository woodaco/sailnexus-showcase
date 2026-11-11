namespace SailNexus.DTOs.Analytics;

public class MarketSegmentationDto
{
    public string Region { get; set; } = string.Empty;
    public List<MarketSegment> Segments { get; set; } = new();
    public Dictionary<string, decimal> SegmentSizes { get; set; } = new();
    public Dictionary<string, decimal> SegmentGrowthRates { get; set; } = new();
}