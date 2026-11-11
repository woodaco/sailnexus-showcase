namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for price analysis results from semantic intelligence system
/// </summary>
public class PriceAnalysisResultDto
{
    public int Id { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public decimal MinPrice { get; set; }
    public decimal MaxPrice { get; set; }
    public decimal PriceStandardDeviation { get; set; }
    public decimal VolatilityFactor { get; set; }
    public decimal AppreciationRate { get; set; }
    public string PriceDistribution { get; set; } = "";
    public int TotalItemsAnalyzed { get; set; }
    public string? GeographicRegion { get; set; }
    public string? TimePeriod { get; set; }
    public string? MarketSegment { get; set; }
    public decimal ConfidenceScore { get; set; }
    public string? PricingInsights { get; set; }
    public string? SeasonalPatterns { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}