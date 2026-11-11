using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;

namespace SailNexus.Managers.Concrete;

public class ScraperAlertsManager : IScraperAlertsManager
{
    private readonly IScraperAlertsRepository _alertsRepository;
    private readonly IScraperRunRepository _scraperRunRepository;
    private readonly IScraperAlertsEngine _alertsEngine;
    private readonly IAuditTrailService _auditTrailService;
    private readonly IHealthService _healthService;
    private readonly ILogger<ScraperAlertsManager> _logger;

    public ScraperAlertsManager(
        IScraperAlertsRepository alertsRepository,
        IScraperRunRepository scraperRunRepository,
        IScraperAlertsEngine alertsEngine,
        IAuditTrailService auditTrailService,
        IHealthService healthService,
        ILogger<ScraperAlertsManager> logger)
    {
        _alertsRepository = alertsRepository;
        _scraperRunRepository = scraperRunRepository;
        _alertsEngine = alertsEngine;
        _auditTrailService = auditTrailService;
        _healthService = healthService;
        _logger = logger;
    }

    public async Task<List<ScraperAlertDto>> GetScraperAlertsAsync(CancellationToken cancellationToken = default)
    {
        var alerts = await _alertsRepository.GetAllAsync();
        return alerts.Select(a => new ScraperAlertDto
        {
            Id = a.Id,
            ScraperConfigurationId = a.ScraperConfigurationId,
            ScraperName = a.ScraperConfiguration.Name,
            Name = a.Name,
            AlertType = a.AlertType.ToString(),
            Condition = a.Condition,
            ThresholdValue = a.ThresholdValue,
            IsActive = a.IsActive,
            NotificationEmails = a.NotificationEmails,
            LastDismissedAt = a.LastDismissedAt,
            SnoozedUntil = a.SnoozedUntil,
            CreatedAt = a.CreatedAt,
            CreatedBy = a.CreatedBy
        }).ToList();
    }

    public async Task<ScraperAlertDto> CreateScraperAlertAsync(CreateScraperAlertRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var alert = new ScraperAlert
        {
            ScraperConfigurationId = request.ScraperConfigurationId,
            Name = request.Name,
            AlertType = Enum.Parse<ScraperAlertType>(request.AlertType),
            Condition = request.Condition,
            ThresholdValue = request.ThresholdValue,
            IsActive = request.IsActive,
            NotificationEmails = request.NotificationEmails,
            CreatedBy = userId
        };

        alert = await _alertsRepository.AddAsync(alert);
        await _auditTrailService.LogActionAsync("CreateAlert", "ScraperAlert", alert.Id, userId, null!, alert, "Alert created");

        return new ScraperAlertDto
        {
            Id = alert.Id,
            ScraperConfigurationId = alert.ScraperConfigurationId,
            Name = alert.Name,
            AlertType = alert.AlertType.ToString(),
            Condition = alert.Condition,
            ThresholdValue = alert.ThresholdValue,
            IsActive = alert.IsActive,
            NotificationEmails = alert.NotificationEmails,
            LastDismissedAt = alert.LastDismissedAt,
            SnoozedUntil = alert.SnoozedUntil,
            CreatedAt = alert.CreatedAt,
            CreatedBy = alert.CreatedBy
        };
    }

    public async Task<ScraperAlertDto> UpdateScraperAlertAsync(int id, UpdateScraperAlertRequest request, string userId, CancellationToken cancellationToken = default)
    {
        var alert = await _alertsRepository.GetByIdAsync(id);
        if (alert == null) throw new ArgumentException("Alert not found");

        var oldValues = new { alert.Name, alert.Condition, alert.ThresholdValue, alert.IsActive };

        alert.Name = request.Name;
        alert.AlertType = Enum.Parse<ScraperAlertType>(request.AlertType);
        alert.Condition = request.Condition;
        alert.ThresholdValue = request.ThresholdValue;
        alert.IsActive = request.IsActive;
        alert.NotificationEmails = request.NotificationEmails;

        alert = await _alertsRepository.UpdateAsync(alert);
        await _auditTrailService.LogDataChangeAsync("ScraperAlert", alert.Id, "UpdateAlert", oldValues, alert, userId);

        return new ScraperAlertDto
        {
            Id = alert.Id,
            ScraperConfigurationId = alert.ScraperConfigurationId,
            Name = alert.Name,
            AlertType = alert.AlertType.ToString(),
            Condition = alert.Condition,
            ThresholdValue = alert.ThresholdValue,
            IsActive = alert.IsActive,
            NotificationEmails = alert.NotificationEmails,
            LastDismissedAt = alert.LastDismissedAt,
            SnoozedUntil = alert.SnoozedUntil,
            CreatedAt = alert.CreatedAt,
            CreatedBy = alert.CreatedBy
        };
    }

    public async Task DeleteScraperAlertAsync(int id, string userId, CancellationToken cancellationToken = default)
    {
        var alert = await _alertsRepository.GetByIdAsync(id);
        if (alert == null) throw new ArgumentException("Alert not found");

        await _alertsRepository.DeleteByIdAsync(id);
        await _auditTrailService.LogActionAsync("DeleteAlert", "ScraperAlert", id, userId, alert, new object(), "Alert deleted");
    }

    public async Task<AlertTestResultDto> TestAlertAsync(int id)
    {
        var alert = await _alertsRepository.GetByIdAsync(id);
        if (alert == null) throw new ArgumentException("Alert not found");

        return await EvaluateAlertAsync(alert);
    }

    /// <summary>
    /// Evaluates an alert by fetching required data and delegating to the engine.
    /// Manager handles I/O, Engine handles pure business logic.
    /// </summary>
    private async Task<AlertTestResultDto> EvaluateAlertAsync(ScraperAlert alert)
    {
        try
        {
            return alert.AlertType switch
            {
                ScraperAlertType.FailureRate => _alertsEngine.EvaluateFailureRateCondition(
                    alert,
                    alert.ScraperConfiguration.SuccessfulRuns,
                    alert.ScraperConfiguration.FailedRuns),

                ScraperAlertType.NoDataFound => _alertsEngine.EvaluateNoDataFoundCondition(
                    alert,
                    await _scraperRunRepository.GetByScraperConfigurationIdAsync(alert.ScraperConfigurationId, alert.ThresholdValue)),

                ScraperAlertType.RuntimeExceeded => _alertsEngine.EvaluateRuntimeExceededCondition(
                    alert,
                    await _scraperRunRepository.GetLatestRunForScraperAsync(alert.ScraperConfigurationId)),

                ScraperAlertType.ErrorThreshold => _alertsEngine.EvaluateErrorThresholdCondition(
                    alert,
                    await GetRecentErrorCountAsync(alert.ScraperConfigurationId)),

                _ => new AlertTestResultDto
                {
                    AlertId = alert.Id,
                    AlertName = alert.Name,
                    IsTriggered = false,
                    Message = "Unknown alert type"
                }
            };
        }
        catch (Exception ex)
        {
            return new AlertTestResultDto
            {
                AlertId = alert.Id,
                AlertName = alert.Name,
                IsTriggered = true, // Consider evaluation errors as alerts
                Message = $"Error evaluating condition: {ex.Message}"
            };
        }
    }

    /// <summary>
    /// Gets the count of failed scraper runs in the last 24 hours.
    /// </summary>
    private async Task<int> GetRecentErrorCountAsync(int scraperConfigurationId)
    {
        var cutoffDate = DateTime.UtcNow.AddHours(-24);
        var runs = await _scraperRunRepository.GetByScraperConfigurationIdAsync(scraperConfigurationId);
        return runs.Count(r => r.StartTime >= cutoffDate && r.Status == ScraperRunStatus.Failed);
    }

    public async Task<SystemHealthDto> GetSystemHealthAsync(CancellationToken cancellationToken = default)
    {
        var health = new SystemHealthDto
        {
            Status = "Healthy",
            Timestamp = DateTime.UtcNow,
            Components = new List<HealthComponentDto>()
        };

        try
        {
            health.Components.Add(await _healthService.GetDatabaseHealthAsync());
            health.Components.Add(await _healthService.GetScraperHealthAsync());
        }
        catch (Exception ex)
        {
            health.Components.Add(new HealthComponentDto { Name = "HealthService", Status = "Unhealthy", Message = ex.Message });
        }

        if (health.Components.Any(c => c.Status == HealthStatus.Unhealthy.ToString()))
        {
            health.Status = HealthStatus.Unhealthy.ToString();
        }
        else if (health.Components.Any(c => c.Status == HealthStatus.Warning.ToString()))
        {
            health.Status = HealthStatus.Warning.ToString();
        }

        return health;
    }

    public async Task<List<ActiveAlertDto>> GetActiveAlertsAsync()
    {
        return await EvaluateTriggeredAlertsAsync(severityFilter: null);
    }

    private string GetAlertSeverity(ScraperAlertType alertType)
    {
        return alertType switch
        {
            ScraperAlertType.ErrorThreshold => "High",
            ScraperAlertType.FailureRate => "High",
            ScraperAlertType.RuntimeExceeded => "Medium",
            ScraperAlertType.NoDataFound => "Medium",
            _ => "Low"
        };
    }

    /// <summary>
    /// Checks whether an alert is currently suppressed by snooze or dismiss.
    /// An alert is suppressed if it is snoozed until a future time, or if it was dismissed
    /// and no new alert history entry exists after the dismiss timestamp.
    /// </summary>
    private bool IsAlertSuppressed(ScraperAlert alert)
    {
        var now = DateTime.UtcNow;

        // Check snooze: alert is silenced until a future time
        if (alert.SnoozedUntil.HasValue && alert.SnoozedUntil.Value > now)
        {
            return true;
        }

        // Check dismiss: alert was acknowledged. It stays dismissed until the condition
        // would have started fresh (we use a 24-hour window as a reasonable re-evaluation period).
        if (alert.LastDismissedAt.HasValue && alert.LastDismissedAt.Value.AddHours(24) > now)
        {
            return true;
        }

        return false;
    }

    /// <summary>
    /// Shared evaluation logic for GetActiveAlertsAsync and GetCriticalAlertsAsync.
    /// When severityFilter is null, returns all triggered alerts.
    /// When severityFilter is specified, only returns alerts matching that severity.
    /// Respects snooze and dismiss suppression.
    /// </summary>
    private async Task<List<ActiveAlertDto>> EvaluateTriggeredAlertsAsync(string? severityFilter)
    {
        try
        {
            var alerts = await _alertsRepository.GetAllAsync();
            var triggeredAlerts = new List<ActiveAlertDto>();

            if (alerts == null || !alerts.Any())
            {
                return triggeredAlerts;
            }

            foreach (var alert in alerts.Where(a => a.IsActive && !IsAlertSuppressed(a)))
            {
                try
                {
                    var testResult = await EvaluateAlertAsync(alert);
                    if (testResult.IsTriggered)
                    {
                        var severity = GetAlertSeverity(alert.AlertType);
                        if (severityFilter == null || severity == severityFilter)
                        {
                            triggeredAlerts.Add(new ActiveAlertDto
                            {
                                AlertId = alert.Id,
                                AlertName = alert.Name,
                                ScraperName = alert.ScraperConfiguration?.Name ?? "Unknown Scraper",
                                AlertType = alert.AlertType.ToString(),
                                Message = testResult.Message ?? "Alert triggered",
                                Severity = severity,
                                TriggeredAt = DateTime.UtcNow
                            });
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error evaluating alert {AlertId}", alert.Id);
                    continue;
                }
            }

            return triggeredAlerts;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in EvaluateTriggeredAlertsAsync");
            return new List<ActiveAlertDto>();
        }
    }

    // Imperial Command Operations
    public async Task DismissAlertAsync(int id, string userId)
    {
        var alert = await _alertsRepository.GetByIdAsync(id);
        if (alert == null) throw new ArgumentException("Alert not found in Imperial records");

        // Acknowledge the current firing without disabling the monitoring rule.
        // The alert will not re-trigger until the condition starts fresh after this timestamp.
        alert.LastDismissedAt = DateTime.UtcNow;
        await _alertsRepository.UpdateAsync(alert);

        await _auditTrailService.LogActionAsync("DismissAlert", "ScraperAlert", id, userId, new object(), alert, "Alert dismissed by Imperial command");
    }

    public async Task<List<ActiveAlertDto>> GetCriticalAlertsAsync()
    {
        return await EvaluateTriggeredAlertsAsync(severityFilter: "High");
    }

    public async Task<int> SilenceNonCriticalAlertsAsync(string userId)
    {
        var alerts = await _alertsRepository.GetAllAsync();
        int silencedCount = 0;
        var silenceUntil = DateTime.UtcNow.AddHours(4); // Silence for 4 hours

        foreach (var alert in alerts.Where(a => a.IsActive))
        {
            var testResult = await EvaluateAlertAsync(alert);
            if (testResult.IsTriggered)
            {
                var severity = GetAlertSeverity(alert.AlertType);
                if (severity != "High") // Silence all non-high severity alerts
                {
                    alert.SnoozedUntil = silenceUntil;
                    await _alertsRepository.UpdateAsync(alert);
                    silencedCount++;
                }
            }
        }

        if (silencedCount > 0)
        {
            await _auditTrailService.LogActionAsync("SilenceNonCriticalAlerts", "ScraperAlert", 0, userId, new object(), new object(), $"Imperial mass silence executed: {silencedCount} alerts snoozed until {silenceUntil:yyyy-MM-dd HH:mm:ss} UTC");
        }

        return silencedCount;
    }
}
