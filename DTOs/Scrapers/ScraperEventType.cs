namespace SailNexus.DTOs.Scrapers;

public enum ScraperEventType
{
    ScraperStarted,
    ScraperCompleted,
    ScraperFailed,
    ScraperStopped,
    ScraperTimeout,
    ScraperError,
    DataQualityIssue,
    PerformanceAlert,
    ScheduleConflict,
    ConfigurationChanged,
    HealthCheckFailed,
    ResourceLimit,
    SiteBlocked,
    RateLimited,
    MaintenanceWindow
}