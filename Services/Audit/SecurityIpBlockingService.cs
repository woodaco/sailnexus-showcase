using SailNexus.Infrastructure;

namespace SailNexus.Services.Audit;

/// <summary>
/// Concrete implementation of <see cref="ISecurityIpBlockingService"/>.
/// Hosts the IP block / unblock / threshold-check logic extracted from the
/// old <c>SecurityMonitoringService.IpBlocking</c> partial-class fragment.
/// </summary>
public sealed class SecurityIpBlockingService : ISecurityIpBlockingService
{
    private readonly ILogger<SecurityIpBlockingService> _logger;
    private readonly ICacheService _cache;
    private readonly IServiceProvider _serviceProvider;
    private readonly ISecurityEventStore _store;
    private readonly SecurityMonitoringConfiguration _config;

    public SecurityIpBlockingService(
        ILogger<SecurityIpBlockingService> logger,
        ICacheService cache,
        IConfiguration configuration,
        IServiceProvider serviceProvider,
        ISecurityEventStore store)
    {
        _logger = logger;
        _cache = cache;
        _serviceProvider = serviceProvider;
        _store = store;
        _config = configuration.GetSection("Security:Monitoring").Get<SecurityMonitoringConfiguration>()
                 ?? new SecurityMonitoringConfiguration();
    }

    // Lazily resolved to break the EventLogger ↔ AlertService ↔ IpBlockingService
    // ctor cycle. See the matching comment in SecurityAlertService.
    private ISecurityEventLogger GetEventLogger() =>
        _serviceProvider.GetRequiredService<ISecurityEventLogger>();

    private ISecurityAlertService GetAlertService() =>
        _serviceProvider.GetRequiredService<ISecurityAlertService>();

    public async Task<bool> ShouldBlockIpAsync(string ipAddress)
    {
        if (_store.BlockedIps.ContainsKey(ipAddress))
        {
            return true;
        }

        if (await IsWhitelistedIpAsync(ipAddress))
        {
            return false;
        }

        if (_store.FailedAttempts.TryGetValue(ipAddress, out var attempts))
        {
            var recentAttempts = attempts.Count(a => DateTime.UtcNow - a < SecurityMonitoringConstants.FailedAttemptsWindow);
            if (recentAttempts >= _config.AutoBlockThresholds.MaxFailedAttempts)
            {
                return true;
            }
        }

        var recentEvents = _store.Events
            .Count(e => e.IpAddress == ipAddress && DateTime.UtcNow - e.Timestamp < SecurityMonitoringConstants.EventBurstWindow);

        return recentEvents >= _config.AutoBlockThresholds.MaxSecurityEventsPerMinute;
    }

    public async Task BlockIpAsync(string ipAddress, string reason, TimeSpan duration)
    {
        var blockUntil = DateTime.UtcNow.Add(duration);
        _store.BlockedIps[ipAddress] = blockUntil;

        await GetEventLogger().LogSecurityEventAsync(new SecurityEvent
        {
            EventType = "ip_blocked",
            Severity = SecurityEventSeverity.High,
            Description = $"IP address blocked: {reason}",
            IpAddress = ipAddress,
            AdditionalData = new Dictionary<string, object>
            {
                ["reason"] = reason,
                ["duration_minutes"] = duration.TotalMinutes,
                ["blocked_until"] = blockUntil
            }
        });

        _logger.LogWarning("IP address {IpAddress} blocked for {Duration} minutes. Reason: {Reason}",
            ipAddress, duration.TotalMinutes, reason);

        await _cache.SetAsync($"blocked_ip:{ipAddress}", blockUntil, duration);

        await GetAlertService().TriggerIpBlockAlertAsync(ipAddress, reason, duration);
    }

    public async Task UnblockIpAsync(string ipAddress)
    {
        _store.BlockedIps.TryRemove(ipAddress, out _);
        await _cache.RemoveAsync($"blocked_ip:{ipAddress}");

        await GetEventLogger().LogSecurityEventAsync(new SecurityEvent
        {
            EventType = "ip_unblocked",
            Severity = SecurityEventSeverity.Low,
            Description = "IP address manually unblocked",
            IpAddress = ipAddress
        });

        _logger.LogInformation("IP address {IpAddress} manually unblocked", ipAddress);
    }

    private Task<bool> IsWhitelistedIpAsync(string ipAddress)
    {
        var whitelist = _config.Whitelist?.IpAddresses ?? Array.Empty<string>();
        return Task.FromResult(whitelist.Contains(ipAddress) || SecurityIpUtilities.IsPrivateIpAddress(ipAddress));
    }
}
