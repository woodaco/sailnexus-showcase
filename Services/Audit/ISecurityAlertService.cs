namespace SailNexus.Services.Audit;

/// <summary>
/// Internal alerting + anomaly-metric helpers for the SecurityMonitoring
/// pipeline. Carved out of the old SecurityMonitoringService god-class
/// in T-0688.
///
/// Surfaces the cross-cutting alert/persist/metric/reputation routines
/// that <see cref="ISecurityEventLogger"/>, <see cref="ISecurityThreatDetector"/>,
/// <see cref="ISecurityGeographyService"/> and <see cref="ISecurityIpBlockingService"/>
/// all depend on, so the partial-class file-split could be deleted
/// without re-introducing shared private state.
/// </summary>
public interface ISecurityAlertService
{
    Task CheckAndTriggerAlertsAsync(SecurityEvent securityEvent);
    Task TriggerIpBlockAlertAsync(string ipAddress, string reason, TimeSpan duration);
    Task UpdateAnomalyMetricsAsync(SecurityEvent securityEvent);
    Task PersistSecurityEventAsync(SecurityEvent securityEvent);
    Task<bool> IsKnownGoodIpAsync(string ipAddress);
    Task<double> GetAverageFailedLoginsAsync(TimeSpan period);
    Task<Dictionary<string, List<int>>> CalculateEventTrendsAsync(List<SecurityEvent> events);
    Task<double> CalculateAnomalyScoreAsync();
}
