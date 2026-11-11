namespace SailNexus.Services.Audit;

/// <summary>
/// Root configuration for the security monitoring pipeline.
/// Bound from <c>Security:Monitoring</c> in appsettings.
/// </summary>
public class SecurityMonitoringConfiguration
{
    public int MaxEventsInMemory { get; set; } = 10000;
    public AlertConfiguration AlertTriggers { get; set; } = new();
    public AutoBlockConfiguration AutoBlockThresholds { get; set; } = new();
    public AnomalyConfiguration AnomalyThresholds { get; set; } = new();
    public SecurityMonitorNotificationConfiguration Notifications { get; set; } = new();
    public WhitelistConfiguration Whitelist { get; set; } = new();
}

public class AlertConfiguration
{
    public SecurityEventSeverity MinSeverityForAlert { get; set; } = SecurityEventSeverity.High;
    public string[] AlertOnEventTypes { get; set; } = Array.Empty<string>();
    public int MaxEventsPerIpPerMinute { get; set; } = 10;
}

public class AutoBlockConfiguration
{
    public int MaxFailedAttempts { get; set; } = 5;
    public int MaxSecurityEventsPerMinute { get; set; } = 20;
    public int DefaultBlockDurationMinutes { get; set; } = 60;
}

public class AnomalyConfiguration
{
    public int MinEventsPerIp { get; set; } = 5;
    public int MinSamePathRequests { get; set; } = 20;
}

/// <summary>
/// Notification settings specific to the security monitoring service
/// (IP block alerts, SMS numbers, etc.). Distinct from
/// <see cref="SailNexus.Models.Configuration.NotificationConfiguration"/>,
/// which is the general-purpose persisted notification configuration entity.
/// </summary>
public class SecurityMonitorNotificationConfiguration
{
    public bool EnableEmailAlerts { get; set; } = true;
    public bool EnableSmsAlerts { get; set; } = false;
    public bool NotifyOnIpBlock { get; set; } = true;
    public string[] AlertEmails { get; set; } = Array.Empty<string>();
    public string[] AlertPhoneNumbers { get; set; } = Array.Empty<string>();
}

public class WhitelistConfiguration
{
    public string[] IpAddresses { get; set; } = Array.Empty<string>();
    public string[] UserIds { get; set; } = Array.Empty<string>();
}
