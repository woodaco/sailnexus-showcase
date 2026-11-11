namespace SailNexus.Services.Audit;

// Event and result models for the security monitoring pipeline.
// Extracted from the old SecurityMonitoringService god-class file when
// the partial-class split was killed in T-0688.

public class SecurityEvent
{
    public string Id { get; set; } = string.Empty;
    public string EventType { get; set; } = string.Empty;
    public SecurityEventSeverity Severity { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? IpAddress { get; set; }
    public string? UserId { get; set; }
    public DateTime Timestamp { get; set; }
    public Dictionary<string, object>? AdditionalData { get; set; }
}

public class SecurityAlert : SecurityEvent
{
    // Inherits all properties from SecurityEvent
}

public class SecurityAnomaly
{
    public string Type { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public SecurityEventSeverity Severity { get; set; }
    public DateTime DetectedAt { get; set; }
    public List<string> AffectedIps { get; set; } = new();
    public List<string> AffectedPaths { get; set; } = new();
}

public class SecurityDashboard
{
    public TimeSpan TimeRange { get; set; }
    public DateTime GeneratedAt { get; set; }
    public int TotalEvents { get; set; }
    public int CriticalEvents { get; set; }
    public int HighEvents { get; set; }
    public int MediumEvents { get; set; }
    public int LowEvents { get; set; }
    public Dictionary<string, int> EventsByType { get; set; } = new();
    public Dictionary<string, int> TopAttackerIps { get; set; } = new();
    public Dictionary<string, List<int>> EventTrends { get; set; } = new();
    public int ActiveBlocks { get; set; }
    public double AnomalyScore { get; set; }
}

public class BlockedClient
{
    public string IpAddress { get; set; } = string.Empty;
    public DateTime BlockedUntil { get; set; }
    public bool IsActive { get; set; }
    public string BlockReason { get; set; } = string.Empty;
    public List<SecurityEventSummary> RecentEvents { get; set; } = new();
}

public class FailedAuthAttempt
{
    public string? IpAddress { get; set; }
    public string? Username { get; set; }
    public string? UserAgent { get; set; }
    public DateTime Timestamp { get; set; }
    public string? Reason { get; set; }
}

public class SecurityReport
{
    public object? ReportPeriod { get; set; }
    public DateTime GeneratedAt { get; set; }
    public int TotalEvents { get; set; }
    public Dictionary<string, int> EventsByType { get; set; } = new();
    public Dictionary<SecurityEventSeverity, int> EventsBySeverity { get; set; } = new();
    public Dictionary<string, int> TopAttackerIps { get; set; } = new();
    public object? AuthenticationAnalysis { get; set; }
    public object? ThreatIntelligence { get; set; }
    public List<string> Recommendations { get; set; } = new();
    public object? ComplianceStatus { get; set; }
}

public class SecurityEventSummary
{
    public string EventType { get; set; } = string.Empty;
    public SecurityEventSeverity Severity { get; set; }
    public string Description { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
}

public class IpMetrics
{
    public int EventCount { get; set; }
    public DateTime LastEventTime { get; set; }
    public HashSet<string> EventTypes { get; set; } = new();
}

public class GlobalSecurityMetrics
{
    public int TotalEvents { get; set; }
    public DateTime LastEventTime { get; set; }
    public Dictionary<SecurityEventSeverity, int> EventCountBySeverity { get; set; } = new();
}

public enum SecurityEventSeverity
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}
