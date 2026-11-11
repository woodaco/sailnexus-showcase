using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Alerts;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Notifications;

namespace SailNexus.Services;

/// <summary>
/// Background service that periodically evaluates admin scraper alert conditions
/// (failure rates, error thresholds, runtime exceeded, no data found).
/// These are operational alerts for administrators monitoring scraper health.
/// Not to be confused with UserAlertTriggerService which handles user-facing price alerts.
///
/// Delegates alert evaluation to IScraperAlertsManager to maintain a single source of truth
/// for alert condition logic. Uses IScraperAlertsRepository for data access instead of
/// querying the DbContext directly.
/// </summary>
public class AlertTriggerService : BackgroundService
{
    private const int CheckIntervalMinutes = 5;
    private const int StartupDelaySeconds = 10;
    private const int RepeatSuppressionHours = 1;
    private const string UnknownScraperName = "Unknown";
    private const string SeverityHigh = "High";
    private const string SeverityMedium = "Medium";
    private const string SeverityLow = "Low";

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<AlertTriggerService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(CheckIntervalMinutes);

    public AlertTriggerService(
        IServiceScopeFactory scopeFactory,
        ILogger<AlertTriggerService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Alert Trigger Service started");

        try
        {
            await Task.Delay(TimeSpan.FromSeconds(StartupDelaySeconds), stoppingToken);
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("Alert Trigger Service cancelled during startup delay");
            return;
        }

        try
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ProcessAlertsAsync(stoppingToken);
                }
                catch (Exception ex) when (!(ex is OperationCanceledException))
                {
                    _logger.LogError(ex, "Error processing alerts in background service");
                }

                // Delay between cycles, breaking out cleanly on shutdown.
                try
                {
                    await Task.Delay(_checkInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Expected when the service is stopping
                    _logger.LogDebug("Alert Trigger Service delay cancelled - service stopping");
                    break;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when the service is stopping
            _logger.LogDebug("Alert Trigger Service main loop cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error in Alert Trigger Service");
        }

        _logger.LogInformation("Alert Trigger Service stopped");
    }

    private async Task ProcessAlertsAsync(CancellationToken cancellationToken = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var alertsRepository = scope.ServiceProvider.GetRequiredService<IScraperAlertsRepository>();
        var alertsManager = scope.ServiceProvider.GetRequiredService<IScraperAlertsManager>();
        var notificationService = scope.ServiceProvider.GetRequiredService<ITransactionalEmailService>();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var activeAlerts = await alertsRepository.GetActiveScraperAlertsAsync();

        _logger.LogDebug("Processing {AlertCount} active alerts", activeAlerts.Count);

        foreach (var alert in activeAlerts)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                // Delegate evaluation to the manager's TestAlertAsync, which uses the
                // ScraperAlertsEngine — single source of truth for alert condition logic.
                var testResult = await alertsManager.TestAlertAsync(alert.Id);

                if (testResult.IsTriggered)
                {
                    await ProcessTriggeredAlert(alert, testResult, notificationService, context, cancellationToken);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing alert {AlertId}: {AlertName}", alert.Id, alert.Name);
            }
        }
    }

    private async Task ProcessTriggeredAlert(
        ScraperAlert alert,
        AlertTestResultDto evaluation,
        ITransactionalEmailService notificationService,
        SailboatNexusContext context,
        CancellationToken cancellationToken = default)
    {
        var recentAlert = await context.AlertHistory
            .Where(h => h.AlertId == alert.Id &&
                        h.TriggeredAt >= DateTime.UtcNow.AddHours(-RepeatSuppressionHours))
            .FirstOrDefaultAsync(cancellationToken);

        if (recentAlert != null)
        {
            _logger.LogDebug("Alert {AlertId} already triggered recently, skipping", alert.Id);
            return;
        }

        // Record the alert trigger
        var alertHistory = new AlertHistory
        {
            AlertId = alert.Id,
            TriggeredAt = DateTime.UtcNow,
            Message = evaluation.Message ?? "",
            CurrentValue = 0, // AlertTestResultDto doesn't expose CurrentValue
            ThresholdValue = 0,
            Severity = GetAlertSeverity(alert.AlertType)
        };

        context.AlertHistory.Add(alertHistory);

        if (!string.IsNullOrEmpty(alert.NotificationEmails))
        {
            var emails = alert.NotificationEmails.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(e => e.Trim())
                .Where(e => !string.IsNullOrEmpty(e))
                .ToList();

            var subject = $"Alert: {alert.Name} - {alert.ScraperConfiguration?.Name ?? UnknownScraperName}";
            var body = BuildAlertEmailBody(alert, evaluation);

            foreach (var email in emails)
            {
                try
                {
                    await notificationService.SendEmailAsync(email, subject, body);
                    _logger.LogInformation("Alert notification sent to {Email} for alert {AlertId}", email, alert.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to send alert notification to {Email} for alert {AlertId}", email, alert.Id);
                }
            }
        }

        await context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Alert {AlertId} triggered and processed: {Message}", alert.Id, evaluation.Message);
    }

    private string BuildAlertEmailBody(ScraperAlert alert, AlertTestResultDto evaluation)
    {
        return $@"
Alert Triggered: {alert.Name}

Scraper: {alert.ScraperConfiguration?.Name ?? UnknownScraperName}
Alert Type: {alert.AlertType}
Threshold: {alert.ThresholdValue}

Message: {evaluation.Message}

Triggered At: {DateTime.UtcNow:yyyy-MM-dd HH:mm:ss} UTC

Please check the admin dashboard for more details.

This is an automated message from SailNexus Alert System.
";
    }

    private string GetAlertSeverity(ScraperAlertType alertType)
    {
        return alertType switch
        {
            ScraperAlertType.ErrorThreshold => SeverityHigh,
            ScraperAlertType.FailureRate => SeverityHigh,
            ScraperAlertType.RuntimeExceeded => SeverityMedium,
            ScraperAlertType.NoDataFound => SeverityMedium,
            _ => SeverityLow
        };
    }
}
