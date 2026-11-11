namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.BoatWatch"/>. Watches a
/// specific boat listing for price moves, removal, return, and seller activity.
///
/// Collapses the legacy types 0 (PriceDrop), 2 (CriteriaMatch),
/// 42 (NewListingForFavoritedModel), and 50 (FavoritePriceDrop) into one Kind
/// via the <see cref="Mode"/> discriminator.
/// </summary>
public sealed class BoatWatchCriteria
{
    /// <summary>
    /// The boat listing this subscription watches. Required for all modes
    /// except <c>model-favorite</c>, which uses <see cref="FavoriteModelId"/>.
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Price at subscription creation time. Used as the reference for
    /// percentage/absolute drop calculations so drops are measured from
    /// "when you started watching" rather than from the current scrape.
    /// </summary>
    public decimal? BasisPrice { get; set; }

    /// <summary>
    /// Absolute drop threshold in currency units. Fire when
    /// <c>BasisPrice - currentPrice >= PriceDropAbs</c>.
    /// </summary>
    public decimal? PriceDropAbs { get; set; }

    /// <summary>
    /// Percentage drop threshold (0–100). Fire when
    /// <c>(BasisPrice - currentPrice) / BasisPrice * 100 >= PriceDropPct</c>.
    /// </summary>
    public decimal? PriceDropPct { get; set; }

    /// <summary>
    /// Fire on any price change, regardless of direction or magnitude.
    /// Intended for high-engagement "patient watcher" persona only.
    /// </summary>
    public bool WatchAnyPriceChange { get; set; } = false;

    /// <summary>
    /// Fire when the boat is marked <c>IsActive=false</c> or <c>IsDeleted=true</c>.
    /// </summary>
    public bool WatchListingRemoved { get; set; } = true;

    /// <summary>
    /// Fire when a previously-removed listing reappears.
    /// </summary>
    public bool WatchListingReturned { get; set; } = true;

    /// <summary>
    /// Fire on detected seller activity patterns (relist, frequent reprices,
    /// description rewrites). Computed by <c>SellerActivityDetectorJob</c>.
    /// </summary>
    public bool WatchSellerActivity { get; set; } = true;

    /// <summary>
    /// Mode discriminator. <c>"default"</c> = a generic boat watch.
    /// <c>"favorite"</c> = legacy FavoritePriceDrop (type 50) — the subscription
    /// is linked to a <see cref="FavoriteId"/>. <c>"model-favorite"</c> =
    /// legacy NewListingForFavoritedModel (type 42) — the subscription watches
    /// a favorited boat model via <see cref="FavoriteModelId"/>.
    /// </summary>
    public string Mode { get; set; } = "default";

    /// <summary>
    /// Set only when <see cref="Mode"/> is <c>"favorite"</c>. References
    /// <c>UserFavorite.Id</c>.
    /// </summary>
    public int? FavoriteId { get; set; }

    /// <summary>
    /// Set only when <see cref="Mode"/> is <c>"model-favorite"</c>. References
    /// <c>UserFavoriteBoat.Id</c> (the boat-model favorite, distinct from a
    /// specific-listing favorite).
    /// </summary>
    public int? FavoriteModelId { get; set; }
}
