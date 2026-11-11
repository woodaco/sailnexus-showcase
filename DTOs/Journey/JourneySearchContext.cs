namespace SailNexus.DTOs.Journey;

/// <summary>
/// Minimal saved-search info attached to a search-bound journey event.
/// </summary>
public class JourneySearchContext
{
    public int SavedSearchId { get; set; }
    public string? Name { get; set; }
    public string? SearchType { get; set; }
    public int? LastResultCount { get; set; }
}
