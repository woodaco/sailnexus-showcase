namespace SailNexus.DTOs.Journey;

/// <summary>
/// Paginated response for <c>GET /api/journey</c>.
/// </summary>
public class JourneyResponse
{
    public List<JourneyEvent> Items { get; set; } = new();

    /// <summary>Opaque cursor for the next page, or null if this is the last page.</summary>
    public string? NextCursor { get; set; }

    /// <summary>Best-effort total count when cheap to compute; null otherwise.</summary>
    public int? TotalCount { get; set; }
}
