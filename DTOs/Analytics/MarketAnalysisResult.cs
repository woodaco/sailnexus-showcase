namespace SailNexus.DTOs.Analytics;

public class MarketAnalysisResult
{
    public int TotalListings { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public int AverageAge { get; set; }
    public decimal AveragePricePerFoot { get; set; }

    public Dictionary<string, int> PriceDistribution { get; set; } = new();
    public Dictionary<string, int> TopMakes { get; set; } = new();
    public Dictionary<string, int> LocationDistribution { get; set; } = new();
    public Dictionary<string, int> LengthDistribution { get; set; } = new();
    public Dictionary<string, int> YearDistribution { get; set; } = new();

    public decimal AverageLength { get; set; }
    public decimal MedianLength { get; set; }
    public decimal AverageBeam { get; set; }
    public decimal AverageDraft { get; set; }

    public GrowthForecastDto? GrowthForecast { get; set; }

    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;
    public string AnalysisScope { get; set; } = string.Empty;
}