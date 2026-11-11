using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Models.Analytics;
using SailNexus.Models.Enums;
using SailNexus.Services.Notifications;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace SailNexus.Services.DataQuality;

public class QualityMonitoringService : BackgroundService, IQualityMonitoringService
{
    private const string StatusHealthy = "Healthy";
    private const string StatusUnhealthy = "Unhealthy";
    private const string StatusWarning = "Warning";
    private const string SeverityCritical = "Critical";
    private const string SeverityHigh = "High";
    private const string SeverityMedium = "Medium";
    private const string SeverityInfo = "Info";
    private const int MaxRecentSnapshots = 100;
    private const int MaxEventsPerCycle = 100;
    private const double EpsilonComparison = 0.001;
    private const double QueueWarningThreshold = 0.8;
    private const string AlertStatusActive = "Active";

    private readonly ILogger<QualityMonitoringService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IServiceProvider _serviceProvider;

    // Monitoring state
    private readonly ConcurrentQueue<QualityEvent> _eventQueue = new();
    private readonly ConcurrentDictionary<string, QualityMonitoringRule> _monitoringRules = new();
    private readonly ConcurrentDictionary<string, DateTime> _lastAlertTimes = new();
    private readonly ConcurrentDictionary<string, QualityMetricsSnapshot> _recentSnapshots = new();

    // Configuration
    private readonly TimeSpan _monitoringInterval;
    private readonly TimeSpan _alertCooldownPeriod;
    private readonly int _maxEventsInQueue;
    private readonly bool _enabled;
    private CancellationToken _stoppingToken;

    public QualityMonitoringService(
        ILogger<QualityMonitoringService> logger,
        IConfiguration configuration,
        IServiceProvider serviceProvider)
    {
        _logger = logger;
        _configuration = configuration;
        _serviceProvider = serviceProvider;

        _monitoringInterval = TimeSpan.FromMinutes(_configuration.GetValue<int>("QualityMonitoring:IntervalMinutes", 5));
        _alertCooldownPeriod = TimeSpan.FromMinutes(_configuration.GetValue<int>("QualityMonitoring:AlertCooldownMinutes", 30));
        _maxEventsInQueue = _configuration.GetValue<int>("QualityMonitoring:MaxEventsInQueue", 1000);
        _enabled = _configuration.GetValue<bool>("QualityMonitoring:Enabled", true);

        InitializeDefaultRules();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _stoppingToken = stoppingToken;

        if (!_enabled)
        {
            _logger.LogInformation("Quality monitoring is disabled");
            return;
        }

        _logger.LogInformation("Quality monitoring service started");

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                await ProcessMonitoringCycle();
                await Task.Delay(_monitoringInterval, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Quality monitoring service stopped");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Critical error in quality monitoring service");
        }
    }

    public Task<QualityMonitoringStatus> GetMonitoringStatusAsync()
    {
        try
        {
            var status = new QualityMonitoringStatus
            {
                IsEnabled = _enabled,
                IsRunning = !_stoppingToken.IsCancellationRequested,
                LastCheck = DateTime.UtcNow,
                ActiveRules = _monitoringRules.Count,
                QueuedEvents = _eventQueue.Count,
                RecentSnapshots = _recentSnapshots.Count,
                UptimeMinutes = DateTime.UtcNow.Subtract(Process.GetCurrentProcess().StartTime).TotalMinutes,
                Configuration = new MonitoringConfiguration
                {
                    MonitoringIntervalMinutes = (int)_monitoringInterval.TotalMinutes,
                    AlertCooldownMinutes = (int)_alertCooldownPeriod.TotalMinutes,
                    MaxEventsInQueue = _maxEventsInQueue,
                    EnabledRules = _monitoringRules.Values.Where(r => r.Enabled).Select(r => r.Name).ToList()
                }
            };

            return Task.FromResult(status);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving monitoring status");
            throw;
        }
    }

    public Task<List<QualityAlert>> GetActiveAlertsAsync()
    {
        try
        {
            var cutoffTime = DateTime.UtcNow.Subtract(TimeSpan.FromHours(24));

            var alerts = _eventQueue.ToArray()
                .Where(e => e.Timestamp > cutoffTime && (e.Severity == SeverityCritical || e.Severity == SeverityHigh))
                .Select(evt => new QualityAlert
                {
                    Id = evt.Id,
                    RuleName = evt.RuleName,
                    MetricName = evt.MetricName,
                    Severity = evt.Severity,
                    Message = evt.Message,
                    Timestamp = evt.Timestamp,
                    Status = AlertStatusActive,
                    Data = evt.Data
                })
                .OrderByDescending(a => a.Timestamp)
                .ToList();

            return Task.FromResult(alerts);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving active alerts");
            throw;
        }
    }

    public async Task AddMonitoringRuleAsync(QualityMonitoringRule rule)
    {
        try
        {
            if (string.IsNullOrEmpty(rule.Id))
            {
                rule.Id = Guid.NewGuid().ToString();
            }

            rule.CreatedAt = DateTime.UtcNow;
            rule.LastModified = DateTime.UtcNow;

            _monitoringRules.AddOrUpdate(rule.Id, rule, (key, oldValue) => rule);

            _logger.LogInformation("Added monitoring rule: {RuleName} for metric {MetricName}",
                rule.Name, rule.MetricName);

            await LogEvent(new QualityEvent
            {
                Id = Guid.NewGuid().ToString(),
                EventType = "RuleAdded",
                RuleName = rule.Name,
                MetricName = rule.MetricName,
                Severity = SeverityInfo,
                Message = $"Monitoring rule '{rule.Name}' added",
                Timestamp = DateTime.UtcNow,
                Data = new Dictionary<string, object> { { "RuleId", rule.Id } }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding monitoring rule {RuleName}", rule.Name);
            throw;
        }
    }

    public async Task RemoveMonitoringRuleAsync(string ruleId)
    {
        try
        {
            if (_monitoringRules.TryRemove(ruleId, out var removedRule))
            {
                _logger.LogInformation("Removed monitoring rule: {RuleName}", removedRule.Name);

                await LogEvent(new QualityEvent
                {
                    Id = Guid.NewGuid().ToString(),
                    EventType = "RuleRemoved",
                    RuleName = removedRule.Name,
                    MetricName = removedRule.MetricName,
                    Severity = SeverityInfo,
                    Message = $"Monitoring rule '{removedRule.Name}' removed",
                    Timestamp = DateTime.UtcNow,
                    Data = new Dictionary<string, object> { { "RuleId", ruleId } }
                });
            }
            else
            {
                throw new ArgumentException($"Monitoring rule with ID '{ruleId}' not found");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing monitoring rule {RuleId}", ruleId);
            throw;
        }
    }

    public async Task ProcessQualitySnapshotAsync(QualityMetricsSnapshot snapshot)
    {
        try
        {
            _recentSnapshots.AddOrUpdate(snapshot.Id, snapshot, (key, oldValue) => snapshot);

            // Clean up old snapshots (keep last MaxRecentSnapshots)
            if (_recentSnapshots.Count > MaxRecentSnapshots)
            {
                var oldestKeys = _recentSnapshots
                    .OrderBy(kvp => kvp.Value.Timestamp)
                    .Take(_recentSnapshots.Count - MaxRecentSnapshots)
                    .Select(kvp => kvp.Key)
                    .ToList();

                foreach (var key in oldestKeys)
                {
                    _recentSnapshots.TryRemove(key, out _);
                }
            }

            await EvaluateMonitoringRules(snapshot);

            _logger.LogDebug("Processed quality snapshot {SnapshotId} with {MetricCount} metrics",
                snapshot.Id, snapshot.Metrics.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing quality snapshot {SnapshotId}", snapshot.Id);
            throw;
        }
    }

    public Task<QualityEventHistory> GetEventHistoryAsync(DateTime startDate, DateTime endDate, string? severityFilter = null)
    {
        try
        {
            var events = new List<QualityEvent>();

            // In a real implementation, this would query a persistent store
            // For now, we'll return events from the queue that match the criteria
            var queueSnapshot = _eventQueue.ToArray();

            events = queueSnapshot
                .Where(e => e.Timestamp >= startDate && e.Timestamp <= endDate)
                .Where(e => severityFilter == null || e.Severity.Equals(severityFilter, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(e => e.Timestamp)
                .ToList();

            var history = new QualityEventHistory
            {
                StartDate = startDate,
                EndDate = endDate,
                TotalEvents = events.Count,
                Events = events,
                SeverityBreakdown = events
                    .GroupBy(e => e.Severity)
                    .ToDictionary(g => g.Key, g => g.Count()),
                EventTypeBreakdown = events
                    .GroupBy(e => e.EventType)
                    .ToDictionary(g => g.Key, g => g.Count())
            };

            return Task.FromResult(history);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving event history for period {StartDate} to {EndDate}",
                startDate, endDate);
            throw;
        }
    }

    public Task<QualityHealthCheck> PerformHealthCheckAsync()
    {
        try
        {
            var healthCheck = new QualityHealthCheck
            {
                CheckTime = DateTime.UtcNow,
                OverallStatus = StatusHealthy,
                Checks = new List<HealthCheckItem>()
            };

            healthCheck.Checks.Add(new HealthCheckItem
            {
                Name = "Monitoring Service",
                Status = _enabled && !_stoppingToken.IsCancellationRequested ? StatusHealthy : StatusUnhealthy,
                Message = _enabled ? "Service is running" : "Service is disabled",
                LastCheck = DateTime.UtcNow
            });

            var queueStatus = _eventQueue.Count < _maxEventsInQueue * QueueWarningThreshold ? StatusHealthy : StatusWarning;
            healthCheck.Checks.Add(new HealthCheckItem
            {
                Name = "Event Queue",
                Status = queueStatus,
                Message = $"Queue contains {_eventQueue.Count} events (limit: {_maxEventsInQueue})",
                LastCheck = DateTime.UtcNow
            });

            var recentDataCount = _recentSnapshots.Count(kvp =>
                DateTime.UtcNow.Subtract(kvp.Value.Timestamp).TotalHours <= 1);

            var dataStatus = recentDataCount > 0 ? StatusHealthy : StatusWarning;
            healthCheck.Checks.Add(new HealthCheckItem
            {
                Name = "Recent Quality Data",
                Status = dataStatus,
                Message = $"{recentDataCount} snapshots in the last hour",
                LastCheck = DateTime.UtcNow
            });

            var activeRulesCount = _monitoringRules.Count(kvp => kvp.Value.Enabled);
            var rulesStatus = activeRulesCount > 0 ? StatusHealthy : StatusWarning;
            healthCheck.Checks.Add(new HealthCheckItem
            {
                Name = "Active Rules",
                Status = rulesStatus,
                Message = $"{activeRulesCount} active monitoring rules",
                LastCheck = DateTime.UtcNow
            });

            // Determine overall status
            if (healthCheck.Checks.Any(c => c.Status == HealthStatus.Unhealthy.ToString()))
            {
                healthCheck.OverallStatus = HealthStatus.Unhealthy.ToString();
            }
            else if (healthCheck.Checks.Any(c => c.Status == HealthStatus.Warning.ToString()))
            {
                healthCheck.OverallStatus = HealthStatus.Warning.ToString();
            }

            return Task.FromResult(healthCheck);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing quality health check");
            return Task.FromResult(new QualityHealthCheck
            {
                CheckTime = DateTime.UtcNow,
                OverallStatus = StatusUnhealthy,
                Checks = new List<HealthCheckItem>
                {
                    new()
                    {
                        Name = "Health Check",
                        Status = StatusUnhealthy,
                        Message = $"Health check failed: {ex.Message}",
                        LastCheck = DateTime.UtcNow
                    }
                }
            });
        }
    }

    // Private implementation methods

    private async Task ProcessMonitoringCycle()
    {
        try
        {
            _logger.LogDebug("Starting monitoring cycle");

            await ProcessEventQueue();

            // Perform periodic health checks
            await PerformPeriodicChecks();

            // Clean up old data
            await CleanupOldData();

            _logger.LogDebug("Monitoring cycle completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in monitoring cycle");
        }
    }

    private async Task ProcessEventQueue()
    {
        var processedCount = 0;
        var maxProcessPerCycle = MaxEventsPerCycle; // Limit processing to avoid blocking

        while (_eventQueue.TryDequeue(out var evt) && processedCount < maxProcessPerCycle)
        {
            try
            {
                await ProcessQualityEvent(evt);
                processedCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing quality event {EventId}", evt.Id);
                // Re-queue the event for retry (with some retry logic in a real implementation)
                _eventQueue.Enqueue(evt);
                break;
            }
        }

        if (processedCount > 0)
        {
            _logger.LogDebug("Processed {ProcessedCount} quality events", processedCount);
        }
    }

    private async Task ProcessQualityEvent(QualityEvent evt)
    {
        _logger.LogInformation("Quality event: {EventType} - {Message} (Severity: {Severity})",
            evt.EventType, evt.Message, evt.Severity);

        if (evt.Severity == DataQualityAlertSeverity.Critical.ToString() || evt.Severity == DataQualityAlertSeverity.High.ToString())
        {
            await SendNotification(evt);
        }

        // Store the event (in a real implementation, this would persist to database)
        await StoreEvent(evt);
    }

    private async Task SendNotification(QualityEvent evt)
    {
        try
        {
            var cooldownKey = $"{evt.RuleName}_{evt.MetricName}";
            if (_lastAlertTimes.TryGetValue(cooldownKey, out var lastAlert))
            {
                if (DateTime.UtcNow.Subtract(lastAlert) < _alertCooldownPeriod)
                {
                    _logger.LogDebug("Skipping notification due to cooldown period for {CooldownKey}", cooldownKey);
                    return;
                }
            }

            _lastAlertTimes.AddOrUpdate(cooldownKey, DateTime.UtcNow, (key, oldValue) => DateTime.UtcNow);

            if (_configuration.GetValue<bool>("QualityAlerts:Email:Enabled", true))
            {
                await SendEmailNotification(evt);
            }

            // Send Slack notification
            if (_configuration.GetValue<bool>("QualityAlerts:Slack:Enabled", false))
            {
                await SendSlackNotification(evt);
            }

            _logger.LogInformation("Sent quality alert notification for {EventType}: {Message}",
                evt.EventType, evt.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending notification for quality event {EventId}", evt.Id);
        }
    }

    private async Task SendEmailNotification(QualityEvent evt)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var emailService = scope.ServiceProvider.GetService<SailNexus.Services.Notifications.ITransactionalEmailService>();
            if (emailService == null)
            {
                _logger.LogWarning("ITransactionalEmailService not available. Cannot send quality alert email.");
                return;
            }

            var recipients = _configuration.GetSection(ConfigurationKeys.QualityAlertsEmailRecipients).Get<List<string>>();
            if (recipients == null || !recipients.Any())
            {
                _logger.LogWarning("No email recipients configured for quality alerts.");
                return;
            }

            var subject = $"[{evt.Severity}] Quality Alert: {evt.RuleName}";
            var htmlBody = $@"
<html><body>
<h2>Quality Alert: {evt.RuleName}</h2>
<p><strong>Severity:</strong> {evt.Severity}</p>
<p><strong>Metric:</strong> {evt.MetricName}</p>
<p><strong>Message:</strong> {evt.Message}</p>
<p><strong>Time:</strong> {evt.Timestamp:u}</p>
</body></html>";

            foreach (var recipient in recipients)
            {
                await emailService.SendEmailAsync(recipient, subject, htmlBody);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email notification for quality event {EventId}", evt.Id);
        }
    }

    private async Task SendSlackNotification(QualityEvent evt)
    {
        try
        {
            var webhookUrl = _configuration.GetValue<string>("QualityAlerts:Slack:WebhookUrl");
            if (string.IsNullOrEmpty(webhookUrl))
            {
                _logger.LogWarning("Slack webhook URL not configured. Cannot send quality alert.");
                return;
            }

            using var scope = _serviceProvider.CreateScope();
            var httpClientFactory = scope.ServiceProvider.GetRequiredService<IHttpClientFactory>();
            using var httpClient = httpClientFactory.CreateClient();

            var payload = new
            {
                text = $"[{evt.Severity}] Quality Alert: {evt.RuleName}",
                blocks = new[]
                {
                    new { type = "section", text = new { type = "mrkdwn", text = $"*[{evt.Severity}] Quality Alert: {evt.RuleName}*\n>{evt.Message}\n_Metric:_ `{evt.MetricName}` | _Time:_ {evt.Timestamp:u}" } }
                }
            };

            var json = JsonSerializer.Serialize(payload);
            var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(webhookUrl, content);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Slack notification failed with status {StatusCode} for event {EventId}",
                    response.StatusCode, evt.Id);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send Slack notification for quality event {EventId}", evt.Id);
        }
    }

    private async Task StoreEvent(QualityEvent evt)
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var auditLog = new AuditLog
            {
                Action = $"QualityEvent:{evt.EventType}",
                EntityType = "QualityEvent",
                Timestamp = evt.Timestamp,
                Severity = evt.Severity,
                Details = JsonSerializer.Serialize(new
                {
                    evt.Id,
                    evt.RuleName,
                    evt.MetricName,
                    evt.Message,
                    evt.Data
                })
            };

            context.AuditLogs.Add(auditLog);
            await context.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist quality event {EventId} to database", evt.Id);
        }
    }

    private async Task PerformPeriodicChecks()
    {
        // Perform periodic system health checks
        var healthCheck = await PerformHealthCheckAsync();

        if (healthCheck.OverallStatus != StatusHealthy)
        {
            await LogEvent(new QualityEvent
            {
                Id = Guid.NewGuid().ToString(),
                EventType = "HealthCheck",
                RuleName = "System Health",
                MetricName = "OverallHealth",
                Severity = healthCheck.OverallStatus == StatusUnhealthy ? SeverityHigh : SeverityMedium,
                Message = $"System health check: {healthCheck.OverallStatus}",
                Timestamp = DateTime.UtcNow,
                Data = new Dictionary<string, object>
                {
                    { "HealthStatus", healthCheck.OverallStatus },
                    { "CheckCount", healthCheck.Checks.Count }
                }
            });
        }
    }

    private Task CleanupOldData()
    {
        // Clean up old snapshots and events
        var cutoffTime = DateTime.UtcNow.Subtract(TimeSpan.FromDays(7));

        var snapshotsToRemove = _recentSnapshots
            .Where(kvp => kvp.Value.Timestamp < cutoffTime)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in snapshotsToRemove)
        {
            _recentSnapshots.TryRemove(key, out _);
        }

        if (snapshotsToRemove.Any())
        {
            _logger.LogDebug("Cleaned up {Count} old quality snapshots", snapshotsToRemove.Count);
        }
        return Task.CompletedTask;
    }

    private async Task EvaluateMonitoringRules(QualityMetricsSnapshot snapshot)
    {
        foreach (var rule in _monitoringRules.Values.Where(r => r.Enabled))
        {
            try
            {
                if (snapshot.Metrics.TryGetValue(rule.MetricName, out var metricValue))
                {
                    var ruleTriggered = EvaluateRule(rule, metricValue);

                    if (ruleTriggered)
                    {
                        await LogEvent(new QualityEvent
                        {
                            Id = Guid.NewGuid().ToString(),
                            EventType = "RuleTriggered",
                            RuleName = rule.Name,
                            MetricName = rule.MetricName,
                            Severity = rule.Severity,
                            Message = GenerateRuleMessage(rule, metricValue),
                            Timestamp = DateTime.UtcNow,
                            Data = new Dictionary<string, object>
                            {
                                { "MetricValue", metricValue },
                                { "ThresholdValue", rule.ThresholdValue },
                                { "Condition", rule.Condition },
                                { "SnapshotId", snapshot.Id }
                            }
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error evaluating monitoring rule {RuleName}", rule.Name);
            }
        }
    }

    private bool EvaluateRule(QualityMonitoringRule rule, double metricValue)
    {
        return rule.Condition.ToLower() switch
        {
            "greaterthan" => metricValue > rule.ThresholdValue,
            "lessthan" => metricValue < rule.ThresholdValue,
            "equals" => Math.Abs(metricValue - rule.ThresholdValue) < EpsilonComparison,
            "notequals" => Math.Abs(metricValue - rule.ThresholdValue) >= 0.001,
            "greaterequal" => metricValue >= rule.ThresholdValue,
            "lessequal" => metricValue <= rule.ThresholdValue,
            _ => false
        };
    }

    private string GenerateRuleMessage(QualityMonitoringRule rule, double metricValue)
    {
        return $"Quality rule '{rule.Name}' triggered: {rule.MetricName} = {metricValue:F2} ({rule.Condition} {rule.ThresholdValue:F2})";
    }

    private Task LogEvent(QualityEvent evt)
    {
        _eventQueue.Enqueue(evt);

        // Prevent queue overflow
        while (_eventQueue.Count > _maxEventsInQueue)
        {
            _eventQueue.TryDequeue(out _);
        }
        return Task.CompletedTask;
    }

    private void InitializeDefaultRules()
    {
        var defaultRules = new List<QualityMonitoringRule>
        {
            new()
            {
                Id = "critical-quality-drop",
                Name = "Critical Quality Drop",
                MetricName = "OverallQuality",
                Condition = "LessThan",
                ThresholdValue = 60.0,
                Severity = "Critical",
                Enabled = true,
                Description = "Alert when overall quality drops below 60%",
                CreatedAt = DateTime.UtcNow
            },
            new()
            {
                Id = "high-error-rate",
                Name = "High Error Rate",
                MetricName = "ValidationErrors",
                Condition = "GreaterThan",
                ThresholdValue = 10.0,
                Severity = "High",
                Enabled = true,
                Description = "Alert when validation errors exceed 10",
                CreatedAt = DateTime.UtcNow
            },
            new()
            {
                Id = "low-completeness",
                Name = "Low Data Completeness",
                MetricName = "Completeness",
                Condition = "LessThan",
                ThresholdValue = 70.0,
                Severity = "Medium",
                Enabled = true,
                Description = "Alert when data completeness drops below 70%",
                CreatedAt = DateTime.UtcNow
            }
        };

        foreach (var rule in defaultRules)
        {
            _monitoringRules.TryAdd(rule.Id, rule);
        }

        _logger.LogInformation("Initialized {Count} default monitoring rules", defaultRules.Count);
    }
}

// Supporting data classes for the monitoring service

public class QualityEvent
{
    public string Id { get; set; } = "";
    public string EventType { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string MetricName { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public Dictionary<string, object> Data { get; set; } = new();
}

public class QualityMonitoringRule
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string MetricName { get; set; } = "";
    public string Condition { get; set; } = "";
    public double ThresholdValue { get; set; }
    public string Severity { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public string Description { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime LastModified { get; set; }
}

public class QualityAlert
{
    public string Id { get; set; } = "";
    public string RuleName { get; set; } = "";
    public string MetricName { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public string Status { get; set; } = "";
    public Dictionary<string, object> Data { get; set; } = new();
}

// Additional supporting classes would be defined here...
