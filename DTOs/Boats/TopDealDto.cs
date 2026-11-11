namespace SailNexus.DTOs.Boats;

/// <summary>
/// Slim listing projection for the Deals tab leaderboard. Sorted by
/// the persisted <see cref="SailNexus.Models.Listings.BoatListing.DealScore"/>.
/// </summary>
public class TopDealDto
{
    public int BoatListingId { get; set; }
    public string Title { get; set; } = "";
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal? LengthOverall { get; set; }
    public decimal Price { get; set; }
    public decimal DealScore { get; set; }
    public decimal? PricePerFoot { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public DateTime FirstSeenDate { get; set; }
    public DateTime LastUpdatedDate { get; set; }
    public int DaysOnMarket { get; set; }
    public bool HasRecentPriceReduction { get; set; }

    /// <summary>
    /// Cached authenticity score from the LLM trust-verification pipeline.
    /// Null = not yet analyzed; otherwise 0-100 where >=80 is trusted.
    /// </summary>
    public decimal? AuthenticityScore { get; set; }
}
