using System.Collections.Generic;

namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.SavedSearchWatch"/>.
/// Fires when a newly-created or updated listing matches the criteria set.
///
/// Two modes: <em>linked</em> (only <see cref="SavedSearchId"/> is set, other
/// fields are ignored — criteria is resolved at match time from the
/// <c>SavedSearch</c> row), and <em>inline</em> (<see cref="SavedSearchId"/>
/// is null, criteria fields are interpreted directly). At most one mode may
/// be used per subscription — validator enforces.
///
/// Collapses legacy types 1 (NewListing) and 40 (SavedSearchMatch).
/// </summary>
public sealed class SavedSearchWatchCriteria
{
    /// <summary>
    /// Linked-mode pointer to an existing <c>SavedSearch</c> row. When set,
    /// all criteria fields below are ignored and re-read from the
    /// <c>SavedSearch</c> row at match time (so edits to the saved search
    /// flow through automatically).
    /// </summary>
    public int? SavedSearchId { get; set; }

    // ===== Inline criteria (used only when SavedSearchId is null) =====

    public List<string>? Makes { get; set; }
    public List<string>? Models { get; set; }
    public List<string>? BoatTypes { get; set; }
    public List<string>? Locations { get; set; }
    public List<string>? HullMaterials { get; set; }

    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }

    public List<string>? RequiredFeatures { get; set; }
    public decimal? MinBluewaterRating { get; set; }
    public string? Keywords { get; set; }

    // ===== Trigger flags =====

    /// <summary>Fire when a newly-created listing matches the criteria.</summary>
    public bool TriggerOnNewListing { get; set; } = true;

    /// <summary>Fire when an existing listing is updated and now matches the criteria.</summary>
    public bool TriggerOnUpdatedListing { get; set; } = true;

    /// <summary>Fire when a listing already in the criteria set has a price change.</summary>
    public bool TriggerOnPriceChange { get; set; } = false;
}
