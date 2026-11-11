using SailNexus.Models.Scheduling;

namespace SailNexus.DTOs.Scheduling;

/// <summary>
/// Dashboard data for the scheduling overview page
/// </summary>
public class ScheduleDashboardData
{
    public DashboardSummary Summary { get; set; } = new();
    public List<ScheduledJobDto> RecentJobs { get; set; } = new();
    public List<ScheduledJobDto> UpcomingJobs { get; set; } = new();
    public List<ScheduleConflictDto> Conflicts { get; set; } = new();
    public ScheduleAnalyticsDto? Analytics { get; set; }
    public SystemHealthData SystemHealth { get; set; } = new();
}

/// <summary>
/// Summary statistics for the dashboard
/// </summary>
public class DashboardSummary
{
    public int TotalJobs { get; set; }
    public int ActiveJobs { get; set; }
    public int CompletedToday { get; set; }
    public int FailedToday { get; set; }
    public double SuccessRate { get; set; }
    public double AvgExecutionTime { get; set; }
    public DateTime? NextJobTime { get; set; }
}

/// <summary>
/// System health data for the dashboard
/// </summary>
public class SystemHealthData
{
    public ScheduleHealthStatus Status { get; set; }
    public double CpuUsage { get; set; }
    public double MemoryUsage { get; set; }
    public int QueueDepth { get; set; }
    public List<string> Alerts { get; set; } = new();
}
