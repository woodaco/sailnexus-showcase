namespace SailNexus.DTOs.Users;

/// <summary>
/// Single entry in the admin activity timeline for a user. Union of
/// boat views, favorites, broker inquiries, showing requests, financing
/// inquiries, and alert firings — unioned server-side and ordered by
/// timestamp descending.
/// </summary>
public class AdminUserActivityEntryDto
{
    /// <summary>
    /// Event discriminator. One of: View, Favorite, BrokerInquiry,
    /// ShowingRequest, FinancingInquiry, AlertFired.
    /// </summary>
    public string EventType { get; set; } = "";

    /// <summary>
    /// UTC timestamp of the event.
    /// </summary>
    public DateTime Timestamp { get; set; }

    /// <summary>
    /// Human-readable one-line summary (e.g., "Viewed 2015 Catalina 380 — $195k").
    /// </summary>
    public string Summary { get; set; } = "";

    /// <summary>
    /// BoatListing ID associated with the event, if any. The frontend
    /// uses this to route to /boats/{id}.
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Optional alert subscription ID, populated when EventType == AlertFired.
    /// </summary>
    public int? AlertSubscriptionId { get; set; }

    /// <summary>
    /// Raw activity entity primary key — needed for client-side de-dup
    /// and as a stable pagination cursor.
    /// </summary>
    public int ActivityId { get; set; }
}

public class AdminUserActivityResponseDto
{
    public List<AdminUserActivityEntryDto> Items { get; set; } = new();
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalCount { get; set; }
    public int TotalPages => PageSize > 0
        ? (int)Math.Ceiling((double)TotalCount / PageSize)
        : 0;
    public bool HasMore => Page < TotalPages;
}
