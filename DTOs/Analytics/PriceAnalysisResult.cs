namespace SailNexus.DTOs.Analytics;

public class PriceAnalysisResult
{
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public decimal StandardDeviation { get; set; }
    public int SampleSize { get; set; }
    public decimal PricePerFoot { get; set; }
    public List<PriceByYear> PricesByYear { get; set; } = new();
}
