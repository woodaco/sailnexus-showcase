namespace SailNexus.Services.DataQuality;

public interface IQualityMonitoringService
{
    Task<QualityMonitoringStatus> GetMonitoringStatusAsync();

    Task<List<QualityAlert>> GetActiveAlertsAsync();

    Task AddMonitoringRuleAsync(QualityMonitoringRule rule);

    Task RemoveMonitoringRuleAsync(string ruleId);

    Task ProcessQualitySnapshotAsync(QualityMetricsSnapshot snapshot);

    Task<QualityEventHistory> GetEventHistoryAsync(DateTime startDate, DateTime endDate, string? severityFilter = null);

    Task<QualityHealthCheck> PerformHealthCheckAsync();
}

// Supporting DTOs for the monitoring service

public class QualityMonitoringStatus
{
    public bool IsEnabled { get; set; }
    public bool IsRunning { get; set; }
    public DateTime LastCheck { get; set; }
    public int ActiveRules { get; set; }
    public int QueuedEvents { get; set; }
    public int RecentSnapshots { get; set; }
    public double UptimeMinutes { get; set; }
    public MonitoringConfiguration Configuration { get; set; } = new();
}

public class MonitoringConfiguration
{
    public int MonitoringIntervalMinutes { get; set; }
    public int AlertCooldownMinutes { get; set; }
    public int MaxEventsInQueue { get; set; }
    public List<string> EnabledRules { get; set; } = new();
}

public class QualityEventHistory
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public int TotalEvents { get; set; }
    public List<QualityEvent> Events { get; set; } = new();
    public Dictionary<string, int> SeverityBreakdown { get; set; } = new();
    public Dictionary<string, int> EventTypeBreakdown { get; set; } = new();
}

public class QualityHealthCheck
{
    public DateTime CheckTime { get; set; }
    public string OverallStatus { get; set; } = "";
    public List<HealthCheckItem> Checks { get; set; } = new();
}

public class HealthCheckItem
{
    public string Name { get; set; } = "";
    public string Status { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime LastCheck { get; set; }
}
