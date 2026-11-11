namespace SailNexus.DTOs.Boats;

/// <summary>
/// Boat model statistics DTO
/// </summary>
public class BoatModelStats
{
    public int BoatId { get; set; }
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int ActiveListingsCount { get; set; }
    public int TotalListingsCount { get; set; }
    public decimal? AverageListingPrice { get; set; }
    public decimal? MedianListingPrice { get; set; }
    public decimal? MinListingPrice { get; set; }
    public decimal? MaxListingPrice { get; set; }
    public decimal? AverageDaysOnMarket { get; set; }
    public decimal DataQualityScore { get; set; }
    public DateTime? LastListingDate { get; set; }
    public DateTime? FirstListingDate { get; set; }
    public List<int> YearsWithListings { get; set; } = new();
}