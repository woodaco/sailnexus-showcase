namespace SailNexus.DTOs.Analytics;

public class MarketAnalysisRequest
{
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public string? Make { get; set; }
    public string? HullType { get; set; }
    public string? Region { get; set; }
}