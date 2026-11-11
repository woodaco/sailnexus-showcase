namespace SailNexus.DTOs.Common;

/// <summary>
/// Represents a recently viewed boat listing for the dashboard.
/// </summary>
public class RecentlyViewedBoatDto
{
    public int Id { get; set; }
    public int BoatListingId { get; set; }
    public string? BoatName { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public decimal Price { get; set; }
    public string? ImageUrl { get; set; }
    public DateTime ViewedAt { get; set; }
}

/// <summary>
/// Types of activity that can appear in the dashboard timeline.
/// </summary>
public enum ActivityTimelineType
{
    Favorited,
    SearchCreated,
    AlertSet,
    BoatViewed
}

/// <summary>
/// Represents a single item in the user's activity timeline on the dashboard.
/// </summary>
public class ActivityTimelineItemDto
{
    public ActivityTimelineType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public int? RelatedEntityId { get; set; }
}

/// <summary>
/// Response wrapper for the dashboard activity timeline endpoint.
/// </summary>
public class DashboardActivityResponse
{
    public List<ActivityTimelineItemDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
}
