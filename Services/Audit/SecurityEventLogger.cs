namespace SailNexus.Services.Audit;

/// <summary>
/// Concrete implementation of <see cref="ISecurityEventLogger"/>.
/// Hosts the event-ingestion and dashboard-read logic extracted from the
/// old <c>SecurityMonitoringService.Events</c> partial-class fragment.
/// </summary>
public sealed class SecurityEventLogger : ISecurityEventLogger
{
    private readonly ILogger<SecurityEventLogger> _logger;
    private readonly ISecurityEventStore _store;
    private readonly ISecurityAlertService _alertService;
    private readonly SecurityMonitoringConfiguration _config;

    public SecurityEventLogger(
        ILogger<SecurityEventLogger> logger,
        IConfiguration configuration,
        ISecurityEventStore store,
        ISecurityAlertService alertService)
    {
        _logger = logger;
        _store = store;
        _alertService = alertService;
        _config = configuration.GetSection("Security:Monitoring").Get<SecurityMonitoringConfiguration>()
                 ?? new SecurityMonitoringConfiguration();
    }

    public async Task LogSecurityEventAsync(SecurityEvent securityEvent)
    {
        securityEvent.Timestamp = DateTime.UtcNow;
        securityEvent.Id = Guid.NewGuid().ToString();

        _store.Events.Enqueue(securityEvent);

        // Keep only recent events in memory (sliding window)
        while (_store.Events.Count > _config.MaxEventsInMemory)
        {
            _store.Events.TryDequeue(out _);
        }

        var logLevel = GetLogLevelForSeverity(securityEvent.Severity);
        _logger.Log(logLevel, "Security Event: {EventType} - {Description} [IP: {IpAddress}, User: {UserId}]",
            securityEvent.EventType, securityEvent.Description, securityEvent.IpAddress, securityEvent.UserId);

        await _alertService.CheckAndTriggerAlertsAsync(securityEvent);

        await _alertService.UpdateAnomalyMetricsAsync(securityEvent);

        await _alertService.PersistSecurityEventAsync(securityEvent);
    }

    public async Task<SecurityDashboard> GetSecurityDashboardAsync(TimeSpan timeRange)
    {
        var cutoffTime = DateTime.UtcNow - timeRange;
        var recentEvents = _store.Events.Where(e => e.Timestamp >= cutoffTime).ToList();

        var dashboard = new SecurityDashboard
        {
            TimeRange = timeRange,
            GeneratedAt = DateTime.UtcNow,
            TotalEvents = recentEvents.Count,
            CriticalEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.Critical),
            HighEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.High),
            MediumEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.Medium),
            LowEvents = recentEvents.Count(e => e.Severity == SecurityEventSeverity.Low),
            EventsByType = recentEvents.GroupBy(e => e.EventType)
                .ToDictionary(g => g.Key, g => g.Count()),
            TopAttackerIps = recentEvents
                .Where(e => !string.IsNullOrEmpty(e.IpAddress))
                .GroupBy(e => e.IpAddress!)
                .OrderByDescending(g => g.Count())
                .Take(SecurityMonitoringConstants.TopAttackerIpsDashboardLimit)
                .ToDictionary(g => g.Key, g => g.Count()),
            EventTrends = await _alertService.CalculateEventTrendsAsync(recentEvents),
            ActiveBlocks = _store.BlockedIps.Count,
            AnomalyScore = await _alertService.CalculateAnomalyScoreAsync()
        };

        return dashboard;
    }

    public async Task<List<SecurityAlert>> GetRecentAlertsAsync(int count = 50)
    {
        await Task.Yield(); // Make method actually async
        var alerts = new List<SecurityAlert>();
        var cutoffTime = DateTime.UtcNow - SecurityMonitoringConstants.AlertLookbackWindow;

        var recentEvents = _store.Events
            .Where(e => e.Timestamp >= cutoffTime && e.Severity >= SecurityEventSeverity.High)
            .OrderByDescending(e => e.Timestamp)
            .Take(count)
            .ToList();

        foreach (var eventItem in recentEvents)
        {
            alerts.Add(new SecurityAlert
            {
                Id = eventItem.Id,
                EventType = eventItem.EventType,
                Severity = eventItem.Severity,
                Description = eventItem.Description,
                IpAddress = eventItem.IpAddress,
                UserId = eventItem.UserId,
                Timestamp = eventItem.Timestamp,
                AdditionalData = eventItem.AdditionalData
            });
        }

        return alerts;
    }

    private static LogLevel GetLogLevelForSeverity(SecurityEventSeverity severity)
    {
        return severity switch
        {
            SecurityEventSeverity.Critical => LogLevel.Critical,
            SecurityEventSeverity.High => LogLevel.Error,
            SecurityEventSeverity.Medium => LogLevel.Warning,
            SecurityEventSeverity.Low => LogLevel.Information,
            _ => LogLevel.Debug
        };
    }
}
