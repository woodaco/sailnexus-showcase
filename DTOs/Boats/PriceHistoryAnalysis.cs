namespace SailNexus.DTOs.Boats;

public class PriceHistoryAnalysis
{
    public string TrendDirection { get; set; } = "";
    public decimal TotalPriceChange { get; set; }
    public decimal PercentageChange { get; set; }
    public decimal AverageMonthlyChange { get; set; }
    public string Analysis { get; set; } = "";
    public DateTime? FirstRecordDate { get; set; }
    public DateTime? LastRecordDate { get; set; }
    public int DataPoints { get; set; }
    public decimal HighestPrice { get; set; }
    public decimal LowestPrice { get; set; }
    public decimal CurrentPrice { get; set; }
    public string Recommendation { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public decimal? PredictedNextPrice { get; set; }
}