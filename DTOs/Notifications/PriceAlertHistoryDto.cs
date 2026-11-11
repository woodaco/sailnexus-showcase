namespace SailNexus.DTOs.Notifications;

/// <summary>
/// DTO for price alert trigger history records
/// </summary>
public class PriceAlertHistoryDto
{
    public int Id { get; set; }
    public int PriceAlertId { get; set; }
    public string AlertName { get; set; } = string.Empty;
    public DateTime TriggeredAt { get; set; }

    /// <summary>
    /// Reason for trigger: "price_drop", "new_listing", "criteria_match",
    /// "great_deal", "similar_to_boat", "similar_to_favorites",
    /// "new_in_cluster", "market_trend"
    /// </summary>
    public string TriggerReason { get; set; } = string.Empty;

    public int MatchingBoatCount { get; set; }
    public List<int> MatchingBoatIds { get; set; } = new();
    public decimal? PriceDropAmount { get; set; }
    public decimal? PriceDropPercentage { get; set; }
    public bool NotificationSent { get; set; }
    public List<string> NotificationChannels { get; set; } = new();
    public string? NotificationError { get; set; }

    /// <summary>
    /// Preview of matching boats (limited to top 5)
    /// </summary>
    public List<MatchingBoatPreviewDto> MatchingBoatsPreview { get; set; } = new();

    // ===== Smart alert tracking fields =====

    /// <summary>
    /// Smart alert type that triggered this history entry
    /// (mirrors PriceAlert.SmartAlertType).
    /// </summary>
    public int? SmartAlertType { get; set; }

    /// <summary>
    /// Match score: DealScore, SimilarityScore, etc. depending on alert type.
    /// </summary>
    public decimal? MatchScore { get; set; }

    /// <summary>
    /// Human-readable match reasons, e.g.
    /// ["High deal score: 85", "Below market: 15%"].
    /// </summary>
    public List<string> MatchReasons { get; set; } = new();
}

/// <summary>
/// Preview information for a matching boat in alert history
/// </summary>
public class MatchingBoatPreviewDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal? Price { get; set; }
    public int? Year { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public string? Location { get; set; }
    public decimal? OldPrice { get; set; }
    public decimal? PriceDropAmount { get; set; }
    public decimal? PriceDropPercentage { get; set; }
}

/// <summary>
/// Request for bulk alert status toggle
/// </summary>
public class BulkAlertStatusRequest
{
    public List<int> AlertIds { get; set; } = new();
    public bool IsActive { get; set; }
}

/// <summary>
/// Request for bulk alert deletion
/// </summary>
public class BulkAlertDeleteRequest
{
    public List<int> AlertIds { get; set; } = new();
}

/// <summary>
/// Request payload for PATCH /api/price-alerts/{id}/mute. When
/// <c>MutedUntil</c> is null, the alert is un-muted and resumes processing
/// immediately. Otherwise the background AlertManager skips the alert until
/// the given UTC timestamp.
/// </summary>
public class MuteAlertRequest
{
    public DateTime? MutedUntil { get; set; }
}

/// <summary>
/// Request payload for the bulk "watch these boats" endpoint used by the
/// comparison view. Creates one FavoritePriceDrop alert per boat, all
/// tagged with the optional shared group name for later filtering.
/// </summary>
public class BulkWatchBoatsRequest
{
    public List<int> BoatIds { get; set; } = new();

    /// <summary>
    /// Optional shortlist label (e.g., "Weekend cruisers"). Defaults to
    /// "Shortlist (N boats)" when omitted.
    /// </summary>
    public string? GroupName { get; set; }
}

/// <summary>
/// Response for bulk operations
/// </summary>
public class BulkOperationResponse
{
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public List<int> FailedIds { get; set; } = new();
    public string Message { get; set; } = string.Empty;
}

public class PaginatedAlertHistoryResponse
{
    public List<PriceAlertHistoryDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages => (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNextPage => Page < TotalPages;
    public bool HasPreviousPage => Page > 1;
}
