namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO representing daily user activity metrics for analytics dashboards.
/// </summary>
public class DailyActivityDto
{
    /// <summary>
    /// The date for which these activity metrics apply.
    /// </summary>
    public DateTime Date { get; set; }

    /// <summary>
    /// Number of unique users who were active on this date.
    /// </summary>
    public int ActiveUsers { get; set; }

    /// <summary>
    /// Number of new user registrations on this date.
    /// </summary>
    public int NewUsers { get; set; }

    /// <summary>
    /// Total number of user sessions on this date.
    /// </summary>
    public int TotalSessions { get; set; }

    /// <summary>
    /// Total number of page views across all sessions.
    /// </summary>
    public int TotalPageViews { get; set; }

    /// <summary>
    /// Number of search queries performed on this date.
    /// </summary>
    public int SearchQueries { get; set; }

    /// <summary>
    /// Number of boat listing views on this date.
    /// </summary>
    public int BoatViews { get; set; }

    /// <summary>
    /// Number of boats added to favorites on this date.
    /// </summary>
    public int FavoritesAdded { get; set; }

    /// <summary>
    /// Number of price alerts created on this date.
    /// </summary>
    public int AlertsCreated { get; set; }

    /// <summary>
    /// Average session duration in minutes.
    /// </summary>
    public double AverageSessionDuration { get; set; }

    /// <summary>
    /// Bounce rate as a percentage (0-100).
    /// </summary>
    public double BounceRate { get; set; }

    /// <summary>
    /// Total count of activity records aggregated.
    /// </summary>
    public int Count { get; set; }
}