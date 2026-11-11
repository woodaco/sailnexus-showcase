namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.DreamBoatWatch"/>.
/// Watches for NEW listings whose Make + Model match a user's dream boat,
/// with optional price/year/length guards. Iteration 2 addition — the
/// counterpart to UserFavoriteBoat (which tracks favored models but had
/// no alert mechanism).
/// </summary>
public sealed class DreamBoatWatchCriteria
{
    /// <summary>
    /// Reference to the <c>UserFavoriteBoat.Id</c> this subscription was
    /// auto-created for. Nullable so ad-hoc dream subscriptions (not tied
    /// to a persisted favorite row) still work.
    /// </summary>
    public int? UserFavoriteBoatId { get; set; }

    /// <summary>
    /// Make filter (case-insensitive, trimmed). Required — a dream without
    /// a make produces too many false positives.
    /// </summary>
    public string Make { get; set; } = string.Empty;

    /// <summary>
    /// Model filter (case-insensitive, substring match). Optional — letting
    /// a user watch "all Catalinas" is valid, though we expect most users
    /// to fill this in.
    /// </summary>
    public string? Model { get; set; }

    /// <summary>Optional maximum price (same currency as the listing).</summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>Optional minimum year (1900..current).</summary>
    public int? MinYear { get; set; }

    /// <summary>Optional maximum year.</summary>
    public int? MaxYear { get; set; }

    /// <summary>Optional minimum length in feet.</summary>
    public decimal? MinLengthFeet { get; set; }

    /// <summary>Optional maximum length in feet.</summary>
    public decimal? MaxLengthFeet { get; set; }

    /// <summary>
    /// Optional region filter — ISO country code or a coarse region tag.
    /// Out of scope for iteration 2 to enforce; stored for future use.
    /// </summary>
    public string? Region { get; set; }
}
