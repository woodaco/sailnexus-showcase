namespace SailNexus.DTOs.Journey;

/// <summary>
/// Query parameters for <c>GET /api/journey</c>. Supports cursor pagination, type
/// filtering, thread filtering, per-boat filtering, and arbitrary date windowing.
/// </summary>
public class JourneyQuery
{
    /// <summary>Inclusive lower bound. Null means no lower bound.</summary>
    public DateTime? Since { get; set; }

    /// <summary>Exclusive upper bound. Null means no upper bound.</summary>
    public DateTime? Until { get; set; }

    /// <summary>
    /// Optional event type filter. When null, all types are returned. Comma-separated
    /// list of <see cref="JourneyEventType"/> names (case-insensitive).
    /// </summary>
    public IReadOnlyList<JourneyEventType>? Types { get; set; }

    /// <summary>Optional thread filter (e.g. "boat:123" or "search:45").</summary>
    public string? ThreadKey { get; set; }

    /// <summary>Optional boat filter. Short-circuits to the thread view for one boat.</summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Opaque pagination cursor. Format is base64(<c>{timestampTicks}:{eventId}</c>).
    /// Callers should pass the <see cref="JourneyResponse.NextCursor"/> from the
    /// previous page back verbatim.
    /// </summary>
    public string? Cursor { get; set; }

    /// <summary>Page size. Clamped server-side to [1, 200].</summary>
    public int Limit { get; set; } = 50;
}
