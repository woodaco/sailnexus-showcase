namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO containing user activity statistics for admin analytics.
/// </summary>
public class UserActivityStatsDto
{
    /// <summary>
    /// Total number of registered users in the system.
    /// </summary>
    public int TotalUsers { get; set; }

    /// <summary>
    /// Number of users active today.
    /// </summary>
    public int ActiveUsersToday { get; set; }

    /// <summary>
    /// Number of users active in the past 7 days.
    /// </summary>
    public int ActiveUsersThisWeek { get; set; }

    /// <summary>
    /// Number of users active in the past 30 days.
    /// </summary>
    public int ActiveUsersThisMonth { get; set; }

    /// <summary>
    /// Number of new user registrations today.
    /// </summary>
    public int NewUsersToday { get; set; }

    /// <summary>
    /// Number of new user registrations in the past 7 days.
    /// </summary>
    public int NewUsersThisWeek { get; set; }

    /// <summary>
    /// Number of new user registrations in the past 30 days.
    /// </summary>
    public int NewUsersThisMonth { get; set; }

    /// <summary>
    /// Average session duration in minutes across all users.
    /// </summary>
    public double AverageSessionDuration { get; set; }

    /// <summary>
    /// Average number of page views per session.
    /// </summary>
    public double AveragePageViews { get; set; }

    /// <summary>
    /// Distribution of users by subscription plan.
    /// Key: Plan name, Value: Number of users.
    /// </summary>
    public Dictionary<string, int> UsersByPlan { get; set; } = new();

    /// <summary>
    /// Daily activity breakdown for the reporting period.
    /// </summary>
    public List<DailyActivityDto> DailyActivity { get; set; } = new();

    /// <summary>
    /// Timestamp when these statistics were generated.
    /// </summary>
    public DateTime GeneratedAt { get; set; }
}