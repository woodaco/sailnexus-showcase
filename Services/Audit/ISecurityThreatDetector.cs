namespace SailNexus.Services.Audit;

/// <summary>
/// Threat detection, blocked-client inventory, failed-auth and security
/// report surface. Extracted from the old
/// <c>SecurityMonitoringService.Detection</c> partial-class fragment in T-0688.
/// </summary>
public interface ISecurityThreatDetector
{
    /// <summary>
    /// Scan the recent event buffer for anomaly signatures (login spikes,
    /// suspicious IPs with multiple events, path scanning, geographical
    /// anomalies).
    /// </summary>
    Task<List<SecurityAnomaly>> DetectAnomaliesAsync();

    /// <summary>
    /// Return all currently/recently blocked clients with their recent
    /// security event context.
    /// </summary>
    Task<List<BlockedClient>> GetBlockedClientsAsync();

    /// <summary>
    /// Return failed authentication attempts in the given window.
    /// </summary>
    Task<List<FailedAuthAttempt>> GetFailedAuthAttemptsAsync(TimeSpan timeRange);

    /// <summary>
    /// Generate a full security report (events, top attackers, auth
    /// analysis, threat intel, recommendations, compliance) for the
    /// supplied window.
    /// </summary>
    Task<SecurityReport> GenerateSecurityReportAsync(DateTime fromDate, DateTime toDate);
}
