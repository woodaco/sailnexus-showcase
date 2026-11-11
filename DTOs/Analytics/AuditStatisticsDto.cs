using SailNexus.DTOs.Common;

namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO containing audit statistics for administrative monitoring and compliance.
/// </summary>
public class AuditStatisticsDto
{
    /// <summary>
    /// Total number of audited actions in the reporting period.
    /// </summary>
    public int TotalActions { get; set; }

    /// <summary>
    /// Number of actions that completed successfully.
    /// </summary>
    public int SuccessfulActions { get; set; }

    /// <summary>
    /// Number of actions that failed or resulted in errors.
    /// </summary>
    public int FailedActions { get; set; }

    /// <summary>
    /// Number of unique users who performed actions.
    /// </summary>
    public int UniqueUsers { get; set; }

    /// <summary>
    /// Breakdown of actions by action type. Key: Action type, Value: Count.
    /// </summary>
    public Dictionary<string, int> ActionBreakdown { get; set; } = new();

    /// <summary>
    /// List of the most frequently performed actions.
    /// </summary>
    public List<ActionCountDto> TopActions { get; set; } = new();

    /// <summary>
    /// Daily activity breakdown for trend analysis.
    /// </summary>
    public List<DailyActivityDto> DailyActivity { get; set; } = new();

    /// <summary>
    /// List of the most active users.
    /// </summary>
    public List<UserActivityDto> TopUsers { get; set; } = new();
}