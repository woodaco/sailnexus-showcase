namespace SailNexus.Services.Audit;

/// <summary>
/// IP blocking surface of the SecurityMonitoring pipeline. Extracted
/// from the old <c>SecurityMonitoringService.IpBlocking</c> partial-class
/// fragment in T-0688. Lets callers (auto-block heuristics, admin tools)
/// reach in for block decisions without dragging in event-logging,
/// detection or geography dependencies.
/// </summary>
public interface ISecurityIpBlockingService
{
    /// <summary>
    /// Check if the supplied IP should be blocked based on whitelist,
    /// failed-attempt thresholds and recent event burst rate.
    /// </summary>
    Task<bool> ShouldBlockIpAsync(string ipAddress);

    /// <summary>
    /// Block the supplied IP for the given duration, log an
    /// <c>ip_blocked</c> security event and fire the configured
    /// notification channel.
    /// </summary>
    Task BlockIpAsync(string ipAddress, string reason, TimeSpan duration);

    /// <summary>
    /// Remove an existing IP block and log an <c>ip_unblocked</c>
    /// security event.
    /// </summary>
    Task UnblockIpAsync(string ipAddress);
}
