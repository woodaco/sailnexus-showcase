namespace SailNexus.DTOs.Boats;

public class FavoriteWithAlertDto
{
    public int Id { get; set; }
    public int BoatListingId { get; set; }
    public string? BoatTitle { get; set; }
    public string? BoatMake { get; set; }
    public string? BoatModel { get; set; }
    public int? Year { get; set; }
    public decimal? Price { get; set; }
    public string? PrimaryImageUrl { get; set; }
    public DateTime CreatedDate { get; set; }
    public string? Notes { get; set; }
    public bool HasAlert { get; set; }
    public int? AlertId { get; set; }

    /// <summary>
    /// Price at the time the user first favorited this boat. Computed from
    /// the earliest PriceHistory row on or before CreatedDate, falling back
    /// to the current BoatListing.Price if no such row exists.
    /// </summary>
    public decimal? PriceWhenFavorited { get; set; }

    /// <summary>
    /// CurrentPrice - PriceWhenFavorited. Negative = price dropped since
    /// favoriting, positive = price went up. Null when either endpoint is
    /// unknown or when there's no meaningful delta.
    /// </summary>
    public decimal? PriceChangeSinceFavorited { get; set; }

    /// <summary>
    /// Percent change: (CurrentPrice - PriceWhenFavorited) / PriceWhenFavorited
    /// × 100. Negative = dropped, positive = went up.
    /// </summary>
    public decimal? PriceChangePercent { get; set; }

    /// <summary>
    /// User-declared buying intent for this favorite. Iteration 2 addition.
    /// Values: Watching=0 (default), Pursuing=1, Passed=2, Dream=3.
    /// Serialized as a string via JsonStringEnumConverter on the wire.
    /// </summary>
    public SailNexus.Models.Listings.InterestStatus Status { get; set; }

    /// <summary>
    /// When the status was last changed. Used by the favorites page to
    /// sort by "recently pursued" and by the voyage collector.
    /// </summary>
    public DateTime StatusChangedAt { get; set; }
}
