using SailNexus.Models.Listings;

namespace SailNexus.DTOs.Analytics;

public class SimilarListingResult
{
    public BoatListing Listing { get; set; } = null!;
    public int ListingId { get; set; }
    public decimal SimilarityScore { get; set; }
    public List<string> SimilarityFactors { get; set; } = new();
    public Dictionary<string, decimal> SimilarityFactorScores { get; set; } = new();
    public decimal PriceDifference { get; set; }
    public List<string> ReasonsSimilar { get; set; } = new();
}
