namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Single payload powering the persistent KPI band at the top of the
/// Analytics page. All four tiles are user-scoped — never global.
/// </summary>
public class UserKpisDto
{
    public WatchlistKpi Watchlist { get; set; } = new();
    public BestDealKpi? BestDeal { get; set; }
    public AlertsKpi Alerts { get; set; } = new();
    public MarketDirectionKpi MarketDirection { get; set; } = new();
    public DateTime ComputedAt { get; set; }
}

public class WatchlistKpi
{
    public int Count { get; set; }
    public decimal CurrentTotalValue { get; set; }
    public decimal? ValueThirtyDaysAgo { get; set; }
    public decimal? DeltaAbsolute { get; set; }
    public decimal? DeltaPercent { get; set; }
}

public class BestDealKpi
{
    public int BoatListingId { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public decimal DealScore { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public bool MatchedSavedSearch { get; set; }
}

public class AlertsKpi
{
    public int MatchesThisWeek { get; set; }
    public int ActiveSubscriptions { get; set; }
}

public class MarketDirectionKpi
{
    /// <summary>
    /// Human-readable label for the segment driving this KPI, e.g.
    /// "Cabin cruisers 30-45ft" or "All market" when the user has no
    /// saved searches.
    /// </summary>
    public string SegmentLabel { get; set; } = "All market";

    /// <summary>
    /// 30-day price delta for the segment. Positive = prices rising.
    /// Null when there's not enough data to compute.
    /// </summary>
    public decimal? ThirtyDayPercent { get; set; }

    public int SampleSize { get; set; }

    /// <summary>
    /// Optional saved-search id this segment was derived from. Lets the
    /// frontend pre-select the segment in the Market tab on click.
    /// </summary>
    public int? SavedSearchId { get; set; }
}
