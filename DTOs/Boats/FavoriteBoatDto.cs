using SailNexus.Models.Listings;

namespace SailNexus.DTOs.Boats;

public class FavoriteBoatDto
{
    public int Id { get; set; }
    public int BoatId { get; set; }

    /// <summary>
    /// User-declared buying intent. Drives the InterestStatusControl on the
    /// listing detail page and the segmented selector on the favorites page.
    /// </summary>
    public InterestStatus Status { get; set; } = InterestStatus.Watching;

    /// <summary>
    /// Timestamp of the last <see cref="Status"/> change.
    /// </summary>
    public DateTime StatusChangedAt { get; set; }

    public string? UserId { get; set; }
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal Price { get; set; }
    public decimal? LengthOverall { get; set; }
    public string? Location { get; set; }
    public string? MainImageUrl { get; set; }
    public decimal? BlueWaterRating { get; set; }
    public string? Source { get; set; }
    public string? SourceUrl { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? Notes { get; set; }
    public bool HasRecentPriceChange { get; set; }

    /// <summary>
    /// Price at the time the user first favorited this boat. Baseline for
    /// the price-change chip on the favorites page.
    /// </summary>
    public decimal? PriceWhenFavorited { get; set; }

    /// <summary>
    /// CurrentPrice - PriceWhenFavorited. Negative = dropped since favoriting,
    /// positive = went up. Null when no meaningful delta is available.
    /// </summary>
    public decimal? PriceChangeSinceFavorited { get; set; }

    /// <summary>
    /// Percent change since favoriting. Negative = dropped.
    /// </summary>
    public decimal? PriceChangePercent { get; set; }

    /// <summary>
    /// True when the user has an active BoatWatch price-drop alert on this
    /// listing. Drives the alert toggle's initial on/off state.
    /// </summary>
    public bool HasAlert { get; set; }

    /// <summary>
    /// The active BoatWatch AlertSubscription id for this listing, when one
    /// exists — so the toggle can target it directly. Null when no alert.
    /// </summary>
    public int? AlertId { get; set; }
}