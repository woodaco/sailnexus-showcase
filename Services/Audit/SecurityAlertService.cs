using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Analytics;
using SailNexus.Services.Notifications;
using System.Text.Json;

namespace SailNexus.Services.Audit;

/// <summary>
/// Concrete implementation of <see cref="ISecurityAlertService"/>.
/// Hosts the alert dispatch, anomaly metric, persistence, IP reputation
/// and event-trend helpers extracted from the old
/// <c>SecurityMonitoringService.Alerts</c> partial-class fragment.
/// </summary>
public sealed class SecurityAlertService : ISecurityAlertService
{
    private readonly ILogger<SecurityAlertService> _logger;
    private readonly ICacheService _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly IEmailService _emailService;
    private readonly ISmsService _smsService;
    private readonly ISecurityEventStore _store;
    private readonly SecurityMonitoringConfiguration _config;

    public SecurityAlertService(
        ILogger<SecurityAlertService> logger,
        ICacheService cache,
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        IEmailService emailService,
        ISmsService smsService,
        ISecurityEventStore store)
    {
        _logger = logger;
        _cache = cache;
        _serviceProvider = serviceProvider;
        _emailService = emailService;
        _smsService = smsService;
        _store = store;
        _config = configuration.GetSection("Security:Monitoring").Get<SecurityMonitoringConfiguration>()
                 ?? new SecurityMonitoringConfiguration();
    }

    // Lazily resolved to break the EventLogger → AlertService → IpBlockingService →
    // EventLogger ctor cycle. The runtime call graph already cycles
    // (LogSecurityEventAsync → CheckAndTriggerAlertsAsync → BlockIpAsync →
    // LogSecurityEventAsync) inside the original god-class; resolving the
    // dependency on first use keeps the cycle at the runtime layer where it
    // is bounded by the existing severity checks.
    private ISecurityIpBlockingService GetIpBlockingService() =>
        _serviceProvider.GetRequiredService<ISecurityIpBlockingService>();

    public async Task CheckAndTriggerAlertsAsync(SecurityEvent securityEvent)
    {
        var alertTriggers = _config.AlertTriggers;

        if (securityEvent.Severity >= alertTriggers.MinSeverityForAlert)
        {
            await TriggerAlertAsync(securityEvent, "Severity threshold exceeded");
        }

        if (alertTriggers.AlertOnEventTypes.Contains(securityEvent.EventType))
        {
            await TriggerAlertAsync(securityEvent, "Critical event type detected");
        }

        await CheckFrequencyTriggersAsync(securityEvent);

        // Check if IP should be auto-blocked
        if (!string.IsNullOrEmpty(securityEvent.IpAddress))
        {
            var ipBlocking = GetIpBlockingService();
            if (await ipBlocking.ShouldBlockIpAsync(securityEvent.IpAddress))
            {
                await ipBlocking.BlockIpAsync(securityEvent.IpAddress, "Automatic block due to suspicious activity",
                    TimeSpan.FromMinutes(_config.AutoBlockThresholds.DefaultBlockDurationMinutes));
            }
        }
    }

    public async Task TriggerIpBlockAlertAsync(string ipAddress, string reason, TimeSpan duration)
    {
        if (_config.Notifications.NotifyOnIpBlock)
        {
            var alert = new SecurityAlert
            {
                Id = Guid.NewGuid().ToString(),
                EventType = "ip_blocked",
                Severity = SecurityEventSeverity.High,
                Description = $"IP {ipAddress} blocked for {reason}",
                IpAddress = ipAddress,
                Timestamp = DateTime.UtcNow
            };

            await SendEmailAlertAsync(alert);
        }
    }

    public async Task UpdateAnomalyMetricsAsync(SecurityEvent securityEvent)
    {
        if (!string.IsNullOrEmpty(securityEvent.IpAddress))
        {
            var cacheKey = $"ip_metrics:{securityEvent.IpAddress}";
            var metrics = await _cache.GetAsync<IpMetrics>(cacheKey) ?? new IpMetrics();

            metrics.EventCount++;
            metrics.LastEventTime = securityEvent.Timestamp;
            metrics.EventTypes.Add(securityEvent.EventType);

            await _cache.SetAsync(cacheKey, metrics, SecurityMonitoringConstants.MetricsCacheTtl);
        }

        var globalKey = "global_security_metrics";
        var globalMetrics = await _cache.GetAsync<GlobalSecurityMetrics>(globalKey) ?? new GlobalSecurityMetrics();

        globalMetrics.TotalEvents++;
        globalMetrics.LastEventTime = securityEvent.Timestamp;
        globalMetrics.EventCountBySeverity[securityEvent.Severity] =
            globalMetrics.EventCountBySeverity.GetValueOrDefault(securityEvent.Severity, 0) + 1;

        await _cache.SetAsync(globalKey, globalMetrics, SecurityMonitoringConstants.MetricsCacheTtl);
    }

    public async Task PersistSecurityEventAsync(SecurityEvent securityEvent)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var auditLog = new AuditLog
            {
                Action = $"SecurityEvent:{securityEvent.EventType}",
                EntityType = "SecurityEvent",
                UserId = securityEvent.UserId,
                IpAddress = securityEvent.IpAddress,
                Timestamp = securityEvent.Timestamp,
                Severity = securityEvent.Severity.ToString().ToUpperInvariant(),
                Details = securityEvent.AdditionalData != null
                    ? JsonSerializer.Serialize(new { securityEvent.Description, securityEvent.AdditionalData })
                    : securityEvent.Description
            };

            context.AuditLogs.Add(auditLog);
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist security event {EventId} to database", securityEvent.Id);
        }
    }

    public async Task<bool> IsKnownGoodIpAsync(string ipAddress)
    {
        var cacheKey = $"good_ip:{ipAddress}";
        var cached = await _cache.GetAsync<bool?>(cacheKey);
        if (cached.HasValue)
        {
            return true;
        }

        var goodReputation = await CheckIpReputationAsync(ipAddress);
        if (goodReputation)
        {
            await _cache.SetAsync(cacheKey, (bool?)true, SecurityMonitoringConstants.RecentEventLookback);
        }

        return goodReputation;
    }

    public Task<double> GetAverageFailedLoginsAsync(TimeSpan period)
    {
        var cutoffTime = DateTime.UtcNow - SecurityMonitoringConstants.FailedLoginBaselineWindow;

        var historicalEvents = _store.Events
            .Where(e => e.EventType == "failed_login" && e.Timestamp >= cutoffTime)
            .ToList();

        if (historicalEvents.Count == 0) return Task.FromResult(SecurityMonitoringConstants.DefaultFailedLoginBaseline);

        var periodsCount = (int)(SecurityMonitoringConstants.FailedLoginBaselineWindow.TotalHours / period.TotalHours);
        return Task.FromResult((double)historicalEvents.Count / Math.Max(1, periodsCount));
    }

    public Task<Dictionary<string, List<int>>> CalculateEventTrendsAsync(List<SecurityEvent> events)
    {
        var trends = new Dictionary<string, List<int>>();
        var hourlyBuckets = new Dictionary<string, Dictionary<int, int>>();

        foreach (var eventItem in events)
        {
            var eventType = eventItem.EventType;
            var hour = eventItem.Timestamp.Hour;

            if (!hourlyBuckets.ContainsKey(eventType))
            {
                hourlyBuckets[eventType] = new Dictionary<int, int>();
            }

            hourlyBuckets[eventType][hour] = hourlyBuckets[eventType].GetValueOrDefault(hour, 0) + 1;
        }

        // Convert to trend arrays (24 hours)
        foreach (var eventType in hourlyBuckets.Keys)
        {
            var hourlyData = new List<int>();
            for (int hour = 0; hour < SecurityMonitoringConstants.HoursPerDay; hour++)
            {
                hourlyData.Add(hourlyBuckets[eventType].GetValueOrDefault(hour, 0));
            }
            trends[eventType] = hourlyData;
        }

        return Task.FromResult(trends);
    }

    public Task<double> CalculateAnomalyScoreAsync()
    {
        var now = DateTime.UtcNow;
        var recentEvents = _store.Events.Where(e => now - e.Timestamp < SecurityMonitoringConstants.RecentEventLookback).ToList();

        if (recentEvents.Count == 0) return Task.FromResult(0.0);

        // Simple anomaly score calculation
        var criticalEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.Critical);
        var highEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.High);
        var uniqueIps = recentEvents.Select(e => e.IpAddress).Distinct().Count();

        var score = (criticalEvents * SecurityMonitoringConstants.CriticalEventWeight
                    + highEvents * SecurityMonitoringConstants.HighEventWeight) / Math.Max(1, uniqueIps);
        return Task.FromResult(Math.Min(SecurityMonitoringConstants.MaxAnomalyScore, (double)score));
    }

    private async Task TriggerAlertAsync(SecurityEvent securityEvent, string alertReason)
    {
        var alert = new SecurityAlert
        {
            Id = Guid.NewGuid().ToString(),
            EventType = securityEvent.EventType,
            Severity = securityEvent.Severity,
            Description = $"{alertReason}: {securityEvent.Description}",
            IpAddress = securityEvent.IpAddress,
            UserId = securityEvent.UserId,
            Timestamp = DateTime.UtcNow,
            AdditionalData = securityEvent.AdditionalData
        };

        if (securityEvent.Severity == SecurityEventSeverity.Critical && _config.Notifications.EnableEmailAlerts)
        {
            await SendEmailAlertAsync(alert);
        }

        // Send SMS alerts for very critical events
        if (securityEvent.Severity == SecurityEventSeverity.Critical &&
            _config.Notifications.EnableSmsAlerts &&
            IsCriticalEventType(securityEvent.EventType))
        {
            await SendSmsAlertAsync(alert);
        }

        _logger.LogWarning("Security alert triggered: {AlertReason} for event {EventType}",
            alertReason, securityEvent.EventType);
    }

    private async Task SendEmailAlertAsync(SecurityAlert alert)
    {
        try
        {
            var recipients = _config.Notifications.AlertEmails;
            if (recipients.Length == 0) return;

            var subject = $"[SECURITY ALERT] {alert.EventType} - {alert.Severity}";
            var body = $@"
                <h2>Security Alert</h2>
                <p><strong>Event Type:</strong> {alert.EventType}</p>
                <p><strong>Severity:</strong> {alert.Severity}</p>
                <p><strong>Description:</strong> {alert.Description}</p>
                <p><strong>IP Address:</strong> {alert.IpAddress ?? "N/A"}</p>
                <p><strong>User ID:</strong> {alert.UserId ?? "N/A"}</p>
                <p><strong>Timestamp:</strong> {alert.Timestamp:yyyy-MM-dd HH:mm:ss} UTC</p>
                {(alert.AdditionalData?.Any() == true ?
                    $"<p><strong>Additional Data:</strong><br/>{JsonSerializer.Serialize(alert.AdditionalData, new JsonSerializerOptions { WriteIndented = true })}</p>" : "")}
            ";

            foreach (var email in recipients)
            {
                await _emailService.SendEmailAsync(email, subject, body);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email alert");
        }
    }

    private async Task SendSmsAlertAsync(SecurityAlert alert)
    {
        try
        {
            var phoneNumbers = _config.Notifications.AlertPhoneNumbers;
            if (phoneNumbers.Length == 0) return;

            var message = $"SECURITY ALERT: {alert.EventType} ({alert.Severity}) - {alert.Description}. IP: {alert.IpAddress ?? "N/A"}. Time: {alert.Timestamp:HH:mm:ss}";

            foreach (var phoneNumber in phoneNumbers)
            {
                await _smsService.SendSmsAsync(phoneNumber, message);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send SMS alert");
        }
    }

    private async Task CheckFrequencyTriggersAsync(SecurityEvent securityEvent)
    {
        var cutoffTime = DateTime.UtcNow - SecurityMonitoringConstants.EventBurstWindow;

        if (!string.IsNullOrEmpty(securityEvent.IpAddress))
        {
            var ipEventCount = _store.Events
                .Count(e => e.IpAddress == securityEvent.IpAddress && e.Timestamp >= cutoffTime);

            if (ipEventCount >= _config.AlertTriggers.MaxEventsPerIpPerMinute)
            {
                await TriggerAlertAsync(securityEvent, "IP frequency threshold exceeded");
            }
        }
    }

    private Task<bool> CheckIpReputationAsync(string ipAddress)
    {
        // Private/internal IPs are always trusted
        if (SecurityIpUtilities.IsPrivateIpAddress(ipAddress)) return Task.FromResult(true);

        // Analyze behavioral patterns from security events for this IP
        var recentEvents = _store.Events
            .Where(e => e.IpAddress == ipAddress &&
                   e.Timestamp > DateTime.UtcNow - SecurityMonitoringConstants.ReputationLookbackWindow)
            .ToList();

        var failedLogins = recentEvents.Count(e => e.EventType == "failed_login");
        var suspiciousActivities = recentEvents.Count(e =>
            e.EventType == "suspicious_activity" || e.Severity == SecurityEventSeverity.Critical);

        // Score based on behavioral patterns
        var riskScore = 0;
        if (failedLogins > SecurityMonitoringConstants.FailedLoginsLowThreshold) riskScore += SecurityMonitoringConstants.FailedLoginsRiskBump;
        if (failedLogins > SecurityMonitoringConstants.FailedLoginsHighThreshold) riskScore += SecurityMonitoringConstants.FailedLoginsRiskBump;
        if (suspiciousActivities > 0) riskScore += SecurityMonitoringConstants.SuspiciousActivityRiskBump;

        // Check for scanning behavior (many distinct paths)
        var distinctPaths = recentEvents
            .Where(e => e.AdditionalData?.ContainsKey("path") == true)
            .Select(e => e.AdditionalData!["path"])
            .Distinct()
            .Count();
        if (distinctPaths > SecurityMonitoringConstants.ScanningPathThreshold) riskScore += SecurityMonitoringConstants.ScanningRiskBump;

        // High risk score = bad reputation
        return Task.FromResult(riskScore < SecurityMonitoringConstants.BadReputationRiskCutoff);
    }

    private static bool IsCriticalEventType(string eventType)
    {
        var criticalTypes = new[] { "data_breach", "privilege_escalation", "system_compromise", "malware_detected" };
        return criticalTypes.Contains(eventType, StringComparer.OrdinalIgnoreCase);
    }
}
