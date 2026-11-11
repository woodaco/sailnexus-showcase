using System.Collections.Concurrent;

namespace SailNexus.Services.Audit;

/// <summary>
/// In-memory store for transient security state shared across the
/// SecurityMonitoring family of services (event logger, alert dispatcher,
/// threat detector, geography service, IP blocking service).
///
/// Registered as a singleton so the state survives the per-request scope
/// of the narrow services that read/write it. Previously this state was
/// kept in static fields on the SecurityMonitoringService god-class
/// (<c>_securityEvents</c>, <c>_blockedIps</c>, <c>_failedAttempts</c>).
/// </summary>
public interface ISecurityEventStore
{
    ConcurrentQueue<SecurityEvent> Events { get; }
    ConcurrentDictionary<string, DateTime> BlockedIps { get; }
    ConcurrentDictionary<string, List<DateTime>> FailedAttempts { get; }
}

public sealed class SecurityEventStore : ISecurityEventStore
{
    public ConcurrentQueue<SecurityEvent> Events { get; } = new();
    public ConcurrentDictionary<string, DateTime> BlockedIps { get; } = new();
    public ConcurrentDictionary<string, List<DateTime>> FailedAttempts { get; } = new();
}
