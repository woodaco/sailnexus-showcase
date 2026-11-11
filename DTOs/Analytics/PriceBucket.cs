namespace SailNexus.DTOs.Analytics;

public class PriceBucket
{
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public int Count { get; set; }
    public decimal Percentage { get; set; }
}
