namespace SailNexus.DTOs.Analytics;

public class RegionalPriceAnalysis
{
    public string Region { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "";
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public int ListingCount { get; set; }
    public decimal PriceDifferenceFromNational { get; set; }
}
