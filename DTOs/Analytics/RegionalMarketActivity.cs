namespace SailNexus.DTOs.Analytics;

public class RegionalMarketActivity
{
    public string Region { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "";
    public int ActiveListings { get; set; }
    public int NewListings { get; set; }
    public int SoldListings { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal ActivityScore { get; set; }
}
