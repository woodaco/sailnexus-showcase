namespace SailNexus.Services.Audit;

/// <summary>
/// Concrete implementation of <see cref="ISecurityThreatDetector"/>.
/// Hosts the anomaly detection, blocked-client inventory and security
/// report logic extracted from the old
/// <c>SecurityMonitoringService.Detection</c> partial-class fragment.
/// </summary>
public sealed class SecurityThreatDetector : ISecurityThreatDetector
{
    private readonly ISecurityEventStore _store;
    private readonly ISecurityAlertService _alertService;
    private readonly ISecurityGeographyService _geographyService;
    private readonly SecurityMonitoringConfiguration _config;

    public SecurityThreatDetector(
        IConfiguration configuration,
        ISecurityEventStore store,
        ISecurityAlertService alertService,
        ISecurityGeographyService geographyService)
    {
        _store = store;
        _alertService = alertService;
        _geographyService = geographyService;
        _config = configuration.GetSection("Security:Monitoring").Get<SecurityMonitoringConfiguration>()
                 ?? new SecurityMonitoringConfiguration();
    }

    public async Task<List<SecurityAnomaly>> DetectAnomaliesAsync()
    {
        var anomalies = new List<SecurityAnomaly>();
        var now = DateTime.UtcNow;
        var cutoffTime = now - SecurityMonitoringConstants.RecentEventLookback;

        var recentEvents = _store.Events.Where(e => e.Timestamp >= cutoffTime).ToList();

        // Anomaly 1: Unusual spike in failed login attempts
        var failedLogins = recentEvents.Count(e => e.EventType == "failed_login");
        var avgFailedLogins = await _alertService.GetAverageFailedLoginsAsync(SecurityMonitoringConstants.RecentEventLookback);

        if (failedLogins > avgFailedLogins * SecurityMonitoringConstants.LoginSpikeMultiplier)
        {
            anomalies.Add(new SecurityAnomaly
            {
                Type = "login_spike",
                Description = $"Unusual spike in failed login attempts: {failedLogins} vs average {avgFailedLogins:F1}",
                Severity = SecurityEventSeverity.High,
                DetectedAt = now,
                AffectedIps = recentEvents
                    .Where(e => e.EventType == "failed_login" && !string.IsNullOrEmpty(e.IpAddress))
                    .Select(e => e.IpAddress!)
                    .Distinct()
                    .ToList()
            });
        }

        // Anomaly 2: New IP addresses with multiple security events
        var ipEventCounts = recentEvents
            .Where(e => !string.IsNullOrEmpty(e.IpAddress))
            .GroupBy(e => e.IpAddress!)
            .Where(g => g.Count() >= _config.AnomalyThresholds.MinEventsPerIp)
            .ToList();

        foreach (var ipGroup in ipEventCounts)
        {
            if (!await _alertService.IsKnownGoodIpAsync(ipGroup.Key))
            {
                anomalies.Add(new SecurityAnomaly
                {
                    Type = "suspicious_ip",
                    Description = $"New IP with multiple security events: {ipGroup.Key} ({ipGroup.Count()} events)",
                    Severity = SecurityEventSeverity.Medium,
                    DetectedAt = now,
                    AffectedIps = new List<string> { ipGroup.Key }
                });
            }
        }

        // Anomaly 3: Unusual patterns in request paths
        var pathEvents = recentEvents
            .Where(e => e.AdditionalData?.ContainsKey("path") == true)
            .GroupBy(e => e.AdditionalData!["path"].ToString())
            .Where(g => g.Count() >= _config.AnomalyThresholds.MinSamePathRequests)
            .ToList();

        foreach (var pathGroup in pathEvents)
        {
            var uniqueIps = pathGroup.Select(e => e.IpAddress).Distinct().Count();
            if (uniqueIps < pathGroup.Count() * SecurityMonitoringConstants.PathScanIpRatioThreshold) // Same path hit by very few IPs (potential bot)
            {
                anomalies.Add(new SecurityAnomaly
                {
                    Type = "path_scanning",
                    Description = $"Potential scanning of path: {pathGroup.Key} ({pathGroup.Count()} requests from {uniqueIps} IPs)",
                    Severity = SecurityEventSeverity.Medium,
                    DetectedAt = now,
                    AffectedPaths = new List<string> { pathGroup.Key! }
                });
            }
        }

        // Anomaly 4: Geographical anomalies (if GeoIP data available)
        await _geographyService.DetectGeographicalAnomaliesAsync(recentEvents, anomalies, now);

        return anomalies;
    }

    public async Task<List<BlockedClient>> GetBlockedClientsAsync()
    {
        var blockedClients = new List<BlockedClient>();

        foreach (var kvp in _store.BlockedIps)
        {
            var client = new BlockedClient
            {
                IpAddress = kvp.Key,
                BlockedUntil = kvp.Value,
                IsActive = DateTime.UtcNow < kvp.Value,
                BlockReason = await GetBlockReasonAsync(kvp.Key)
            };

            // Get recent events for this IP
            client.RecentEvents = _store.Events
                .Where(e => e.IpAddress == kvp.Key)
                .OrderByDescending(e => e.Timestamp)
                .Take(SecurityMonitoringConstants.RecentEventsPerIpLimit)
                .Select(e => new SecurityEventSummary
                {
                    EventType = e.EventType,
                    Severity = e.Severity,
                    Description = e.Description,
                    Timestamp = e.Timestamp
                })
                .ToList();

            blockedClients.Add(client);
        }

        return blockedClients.OrderByDescending(c => c.BlockedUntil).ToList();
    }

    public Task<List<FailedAuthAttempt>> GetFailedAuthAttemptsAsync(TimeSpan timeRange)
    {
        var cutoffTime = DateTime.UtcNow - timeRange;
        var failedAttempts = new List<FailedAuthAttempt>();

        var authEvents = _store.Events
            .Where(e => e.EventType == "failed_login" && e.Timestamp >= cutoffTime)
            .OrderByDescending(e => e.Timestamp)
            .ToList();

        foreach (var eventItem in authEvents)
        {
            failedAttempts.Add(new FailedAuthAttempt
            {
                IpAddress = eventItem.IpAddress,
                Username = eventItem.AdditionalData?.GetValueOrDefault("username")?.ToString(),
                UserAgent = eventItem.AdditionalData?.GetValueOrDefault("user_agent")?.ToString(),
                Timestamp = eventItem.Timestamp,
                Reason = eventItem.Description
            });
        }

        return Task.FromResult(failedAttempts);
    }

    public async Task<SecurityReport> GenerateSecurityReportAsync(DateTime fromDate, DateTime toDate)
    {
        var events = _store.Events
            .Where(e => e.Timestamp >= fromDate && e.Timestamp <= toDate)
            .ToList();

        var report = new SecurityReport
        {
            ReportPeriod = new { From = fromDate, To = toDate },
            GeneratedAt = DateTime.UtcNow,
            TotalEvents = events.Count,
            EventsByType = events.GroupBy(e => e.EventType).ToDictionary(g => g.Key, g => g.Count()),
            EventsBySeverity = events.GroupBy(e => e.Severity).ToDictionary(g => g.Key, g => g.Count()),
            TopAttackerIps = events
                .Where(e => !string.IsNullOrEmpty(e.IpAddress))
                .GroupBy(e => e.IpAddress!)
                .OrderByDescending(g => g.Count())
                .Take(SecurityMonitoringConstants.TopAttackerIpsReportLimit)
                .ToDictionary(g => g.Key, g => g.Count()),
            AuthenticationAnalysis = AnalyzeAuthenticationEvents(events),
            ThreatIntelligence = GatherThreatIntelligence(events),
            Recommendations = GenerateSecurityRecommendations(events),
            ComplianceStatus = CheckComplianceStatus(events)
        };

        await Task.CompletedTask;
        return report;
    }

    private Task<string> GetBlockReasonAsync(string ipAddress)
    {
        var blockEvent = _store.Events
            .Where(e => e.EventType == "ip_blocked" && e.IpAddress == ipAddress)
            .OrderByDescending(e => e.Timestamp)
            .FirstOrDefault();

        return Task.FromResult(blockEvent?.AdditionalData?.GetValueOrDefault("reason")?.ToString() ?? "Unknown");
    }

    private static object AnalyzeAuthenticationEvents(List<SecurityEvent> events)
    {
        var authEvents = events.Where(e => e.EventType.Contains("login") || e.EventType.Contains("auth")).ToList();

        return new
        {
            TotalAttempts = authEvents.Count,
            FailedAttempts = authEvents.Count(e => e.EventType == "failed_login"),
            SuccessfulLogins = authEvents.Count(e => e.EventType == "successful_login"),
            UniqueUsers = authEvents.Select(e => e.UserId).Distinct().Count(),
            UniqueIps = authEvents.Select(e => e.IpAddress).Distinct().Count(),
            TopFailedUsernames = authEvents
                .Where(e => e.EventType == "failed_login" && e.AdditionalData?.ContainsKey("username") == true)
                .GroupBy(e => e.AdditionalData!["username"].ToString())
                .OrderByDescending(g => g.Count())
                .Take(SecurityMonitoringConstants.TopFailedUsernamesLimit)
                .ToDictionary(g => g.Key ?? string.Empty, g => g.Count())
        };
    }

    private static object GatherThreatIntelligence(List<SecurityEvent> events)
    {
        var suspiciousIps = events
            .Where(e => !string.IsNullOrEmpty(e.IpAddress))
            .GroupBy(e => e.IpAddress!)
            .Where(g => g.Count() >= SecurityMonitoringConstants.SuspiciousIpThreshold)
            .Select(g => g.Key)
            .ToList();

        return new
        {
            SuspiciousIps = suspiciousIps,
            KnownThreatPatterns = IdentifyThreatPatterns(events),
            GeographicalDistribution = AnalyzeGeographicalDistribution(events)
        };
    }

    private static List<string> GenerateSecurityRecommendations(List<SecurityEvent> events)
    {
        var recommendations = new List<string>();

        var criticalCount = events.Count(e => e.Severity == SecurityEventSeverity.Critical);
        if (criticalCount > SecurityMonitoringConstants.CriticalEventThreshold)
        {
            recommendations.Add("High number of critical security events detected. Consider implementing additional access controls.");
        }

        var failedLoginCount = events.Count(e => e.EventType == "failed_login");
        if (failedLoginCount > SecurityMonitoringConstants.FailedLoginThreshold)
        {
            recommendations.Add("Excessive failed login attempts. Consider implementing account lockout policies and CAPTCHA.");
        }

        var uniqueAttackerIps = events
            .Where(e => !string.IsNullOrEmpty(e.IpAddress))
            .GroupBy(e => e.IpAddress!)
            .Count(g => g.Count() >= SecurityMonitoringConstants.PerIpEventThreshold);

        if (uniqueAttackerIps > SecurityMonitoringConstants.AttackerIpClusterThreshold)
        {
            recommendations.Add("Multiple IPs with suspicious activity. Consider implementing geographical restrictions.");
        }

        return recommendations;
    }

    private static object CheckComplianceStatus(List<SecurityEvent> events)
    {
        // Evaluate compliance based on actual security event patterns
        var pciIssues = new List<string>();
        var soxIssues = new List<string>();
        var gdprIssues = new List<string>();

        var failedLogins = events.Count(e => e.EventType == "failed_login");
        var dataAccessEvents = events.Count(e => e.EventType.Contains("data_access") || e.EventType.Contains("export"));
        var criticalEvents = events.Count(e => e.Severity == SecurityEventSeverity.Critical);
        var privilegeEscalations = events.Count(e => e.EventType == "privilege_escalation");

        // PCI DSS checks - payment card data security
        if (failedLogins > SecurityMonitoringConstants.PciFailedLoginThreshold)
            pciIssues.Add("Excessive failed login attempts may indicate brute force attack");
        if (criticalEvents > SecurityMonitoringConstants.PciCriticalEventThreshold)
            pciIssues.Add("Multiple critical security events require investigation");

        // SOX checks - financial controls and audit trails
        if (privilegeEscalations > 0)
            soxIssues.Add($"{privilegeEscalations} privilege escalation event(s) detected");
        if (events.Count(e => e.EventType == "unauthorized_access") > 0)
            soxIssues.Add("Unauthorized access attempts detected");

        // GDPR checks - data protection
        if (dataAccessEvents > SecurityMonitoringConstants.GdprDataAccessThreshold)
            gdprIssues.Add("High volume of data access events may need review");
        if (events.Any(e => e.EventType == "data_breach"))
            gdprIssues.Add("Data breach event detected - immediate action required");

        return new
        {
            PCI_DSS = new { Status = pciIssues.Count == 0 ? "Compliant" : "Review Required", Issues = pciIssues },
            SOX = new { Status = soxIssues.Count == 0 ? "Compliant" : "Review Required", Issues = soxIssues },
            GDPR = new { Status = gdprIssues.Count == 0 ? "Compliant" : "Review Required", Issues = gdprIssues }
        };
    }

    private static List<string> IdentifyThreatPatterns(List<SecurityEvent> events)
    {
        var patterns = new List<string>();

        // Pattern: Scanning behavior
        var pathEvents = events
            .Where(e => e.AdditionalData?.ContainsKey("path") == true)
            .GroupBy(e => e.IpAddress)
            .Where(g => g.Select(e => e.AdditionalData!["path"]).Distinct().Count() > SecurityMonitoringConstants.DirectoryScanPathThreshold);

        if (pathEvents.Any())
        {
            patterns.Add("Directory/Path scanning detected");
        }

        // Pattern: Credential stuffing
        var loginEvents = events
            .Where(e => e.EventType == "failed_login")
            .GroupBy(e => e.IpAddress)
            .Where(g => g.Count() > SecurityMonitoringConstants.CredentialStuffingThreshold);

        if (loginEvents.Any())
        {
            patterns.Add("Potential credential stuffing attack");
        }

        return patterns;
    }

    private static object AnalyzeGeographicalDistribution(List<SecurityEvent> events)
    {
        // Analyze geographical distribution from IP addresses in security events
        var ipGroups = events
            .Where(e => !string.IsNullOrEmpty(e.IpAddress))
            .GroupBy(e => e.IpAddress!)
            .Select(g => new
            {
                IpAddress = g.Key,
                EventCount = g.Count(),
                IsPrivate = SecurityIpUtilities.IsPrivateIpAddress(g.Key),
                EventTypes = g.Select(e => e.EventType).Distinct().ToList(),
                FirstSeen = g.Min(e => e.Timestamp),
                LastSeen = g.Max(e => e.Timestamp)
            })
            .OrderByDescending(g => g.EventCount)
            .Take(SecurityMonitoringConstants.TopGeoIpsLimit)
            .ToList();

        return new
        {
            TotalUniqueIps = ipGroups.Count,
            PrivateIps = ipGroups.Count(g => g.IsPrivate),
            PublicIps = ipGroups.Count(g => !g.IsPrivate),
            TopIpsByActivity = ipGroups.Take(SecurityMonitoringConstants.TopGeoIpsDisplayLimit).Select(g => new
            {
                g.IpAddress,
                g.EventCount,
                g.IsPrivate,
                g.EventTypes
            }).ToList()
        };
    }
}
