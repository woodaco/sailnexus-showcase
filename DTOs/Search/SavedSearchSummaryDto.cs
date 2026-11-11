namespace SailNexus.DTOs.Search;

/// <summary>
/// Canonical wire shape for a saved search across every endpoint that exposes
/// one (the /api/saved-searches/* CRUD endpoints, the embedded list on
/// /api/dashboard, and the /api/dashboard/saved-searches/* admin shortcuts).
/// </summary>
public class SavedSearchSummaryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SearchType { get; set; } = "listings";

    /// <summary>
    /// JSON-serialized BoatListingSearchRequest (when SearchType == "listings")
    /// or BoatModelSearchCriteria (when SearchType == "models"). Consumers
    /// parse client-side; serializing as a string keeps the wire shape
    /// homogeneous regardless of search type.
    /// </summary>
    public string? SearchCriteria { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? LastRunDate { get; set; }
    public int ResultCount { get; set; }
    public bool AlertEnabled { get; set; }
    public string? AlertFrequency { get; set; }
    public int? AlertId { get; set; }

    /// <summary>
    /// Normalized filter fields projected from the typed SavedSearch columns.
    /// Consumers (e.g. the Analytics segment selector) can use these directly
    /// without parsing the <see cref="SearchCriteria"/> JSON blob.
    /// </summary>
    public string? Make { get; set; }
    public string? Model { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string? Location { get; set; }
}
