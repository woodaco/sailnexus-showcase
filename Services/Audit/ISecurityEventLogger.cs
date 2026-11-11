namespace SailNexus.Services.Audit;

/// <summary>
/// Event ingestion + dashboard / alert read surface for the
/// SecurityMonitoring pipeline. Extracted from the old
/// <c>SecurityMonitoringService.Events</c> partial-class fragment in T-0688.
/// </summary>
public interface ISecurityEventLogger
{
    /// <summary>
    /// Record a security event, fan it out to the alert dispatcher,
    /// the anomaly metric pipeline and the audit-log persistence layer.
    /// </summary>
    Task LogSecurityEventAsync(SecurityEvent securityEvent);

    /// <summary>
    /// Build a dashboard snapshot from the recent in-memory event buffer.
    /// </summary>
    Task<SecurityDashboard> GetSecurityDashboardAsync(TimeSpan timeRange);

    /// <summary>
    /// Return the most recent high/critical-severity events as alerts.
    /// </summary>
    Task<List<SecurityAlert>> GetRecentAlertsAsync(int count = 50);
}
