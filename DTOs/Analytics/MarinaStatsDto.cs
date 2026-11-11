
namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing marina statistics and listing metrics
/// </summary>
public class MarinaStats
{
    public int MarinaId { get; set; }

    public string MarinaName { get; set; } = "";

    public int ActiveListingsCount { get; set; }

    public int TotalListingsCount { get; set; }

    public decimal? AverageListingPrice { get; set; }

    public decimal? MedianListingPrice { get; set; }

    public decimal? MinListingPrice { get; set; }

    public decimal? MaxListingPrice { get; set; }

    public decimal? AverageBoatLength { get; set; }

    public int UniqueBoatMakes { get; set; }
}