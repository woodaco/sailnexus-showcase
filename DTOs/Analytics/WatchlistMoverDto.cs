namespace SailNexus.DTOs.Analytics;

/// <summary>
/// A favorited listing whose price changed within the lookback window.
/// Powers the Pulse tab "Watchlist movers" table.
/// </summary>
public class WatchlistMoverDto
{
    public int BoatListingId { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal CurrentPrice { get; set; }
    public decimal PriceAtWindowStart { get; set; }
    public decimal PriceDelta { get; set; }
    public decimal PriceDeltaPercent { get; set; }
    public int DaysOnMarket { get; set; }
    public decimal? DealScore { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public DateTime LastUpdatedDate { get; set; }
    public DateTime FirstSeenDate { get; set; }

    /// <summary>
    /// Cached authenticity score from the LLM trust-verification pipeline.
    /// Null = not yet analyzed; otherwise 0-100 where >=80 is trusted.
    /// </summary>
    public decimal? AuthenticityScore { get; set; }
}
