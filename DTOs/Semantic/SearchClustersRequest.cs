namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request DTO for searching semantic clusters
/// </summary>
public class SearchClustersRequest
{
    public string? SearchTerm { get; set; }
    public string? MarketCategory { get; set; }
    public decimal? MinCoherenceScore { get; set; }
    public int? MinSize { get; set; }
    public int Skip { get; set; } = 0;
    public int Take { get; set; } = 50;
}