using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Models.Security;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that performs periodic log integrity verification.
///
/// This job ensures the tamper-evident hash chain remains intact by:
/// 1. Verifying recent log entries have valid hash chains
/// 2. Detecting any gaps or tampering in the chain
/// 3. Performing random sampling of historical entries
/// 4. Notifying administrators of any integrity issues
///
/// Runs hourly by default, with configurable verification depth.
/// </summary>
public class LogIntegrityVerificationJob
{
    private readonly ILogIntegrityService _logIntegrityService;
    private readonly IHubContext<NotificationHub> _notificationHubContext;
    private readonly ILogger<LogIntegrityVerificationJob> _logger;
    private readonly IConfiguration _configuration;
    private readonly IStructuredLoggingService _structuredLogging;

    public LogIntegrityVerificationJob(
        ILogIntegrityService logIntegrityService,
        IHubContext<NotificationHub> notificationHubContext,
        ILogger<LogIntegrityVerificationJob> logger,
        IConfiguration configuration,
        IStructuredLoggingService structuredLogging)
    {
        _logIntegrityService = logIntegrityService;
        _notificationHubContext = notificationHubContext;
        _logger = logger;
        _configuration = configuration;
        _structuredLogging = structuredLogging;
    }

    /// <summary>
    /// Performs quick integrity verification - runs hourly.
    /// Verifies recent entries and performs tampering detection.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("maintenance")]
    public async Task PerformQuickVerificationAsync()
    {
        var correlationId = _structuredLogging.CreateCorrelationId();
        _structuredLogging.LogBusinessOperation("LogIntegrityQuickCheck", "LogIntegrityVerificationJob",
            LogLevel.Information, "Starting quick log integrity verification", correlationId: correlationId);

        try
        {
            // Get verification window from config (default: last 24 hours)
            var verificationHours = _configuration.GetValue<int>("Security:LogIntegrity:QuickVerificationHours", 24);
            var endDate = DateTime.UtcNow;
            var startDate = endDate.AddHours(-verificationHours);

            _logger.LogInformation("Verifying log integrity for last {Hours} hours", verificationHours);

            // Perform quick tampering detection
            var tamperingIssues = await _logIntegrityService.DetectTamperingAsync();

            if (tamperingIssues.Any())
            {
                _logger.LogWarning("Tampering detection found {IssueCount} potential issues", tamperingIssues.Count);

                // Categorize issues by severity
                var criticalIssues = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.Critical);
                var highIssues = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.High);

                // Send notification for critical or high severity issues
                if (criticalIssues > 0 || highIssues > 0)
                {
                    await NotifyIntegrityIssuesAsync(tamperingIssues);
                }
            }

            // Verify entries in the recent window
            var verificationResult = await _logIntegrityService.VerifyLogIntegrityAsync(startDate, endDate);

            if (!verificationResult.IsIntegrityValid)
            {
                _logger.LogWarning(
                    "Log integrity verification found issues. Valid: {Valid}, Invalid: {Invalid}, Missing: {Missing}",
                    verificationResult.ValidEntries,
                    verificationResult.InvalidEntries,
                    verificationResult.MissingEntries);

                await NotifyVerificationFailureAsync(verificationResult);
            }
            else
            {
                _logger.LogInformation(
                    "Quick log integrity verification passed. Verified {Count} entries in {Duration}ms",
                    verificationResult.TotalEntriesVerified,
                    (verificationResult.VerificationEndTime - verificationResult.VerificationStartTime).TotalMilliseconds);
            }

            // Mark verified entries
            var stats = await _logIntegrityService.GetStatisticsAsync();
            if (verificationResult.ValidEntries > 0 && stats.OldestEntry.HasValue)
            {
                var chainLength = await _logIntegrityService.GetChainLengthAsync();
                if (chainLength > 0)
                {
                    // Mark last 24 hours as verified
                    var recentEntryCount = verificationResult.TotalEntriesVerified;
                    var endSequence = chainLength;
                    var startSequence = Math.Max(1, endSequence - recentEntryCount + 1);
                    await _logIntegrityService.MarkEntriesVerifiedAsync(startSequence, endSequence);
                }
            }

            _structuredLogging.LogBusinessOperation("LogIntegrityQuickCheck", "LogIntegrityVerificationJob",
                LogLevel.Information,
                $"Quick verification completed. Valid: {verificationResult.ValidEntries}, Issues: {tamperingIssues.Count}",
                correlationId: correlationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during quick log integrity verification");
            _structuredLogging.LogError(ex, "LogIntegrityQuickCheck", "LogIntegrityVerificationJob",
                "Error during quick verification", correlationId);
            throw; // Re-throw for Hangfire retry
        }
    }

    /// <summary>
    /// Performs full chain verification - runs daily or on-demand.
    /// Verifies the entire hash chain from beginning to end.
    /// </summary>
    [AutomaticRetry(Attempts = 1, DelaysInSeconds = new[] { 600 })]
    [Queue("low-priority")]
    public async Task PerformFullVerificationAsync()
    {
        var correlationId = _structuredLogging.CreateCorrelationId();
        _structuredLogging.LogBusinessOperation("LogIntegrityFullCheck", "LogIntegrityVerificationJob",
            LogLevel.Information, "Starting full chain log integrity verification", correlationId: correlationId);

        try
        {
            var stats = await _logIntegrityService.GetStatisticsAsync();
            _logger.LogInformation(
                "Starting full chain verification. Total entries: {TotalEntries}, Unverified: {Unverified}",
                stats.TotalEntries, stats.UnverifiedEntries);

            if (stats.TotalEntries == 0)
            {
                _logger.LogInformation("No entries in hash chain. Skipping full verification.");
                return;
            }

            var verificationResult = await _logIntegrityService.VerifyFullChainIntegrityAsync();
            var duration = verificationResult.VerificationEndTime - verificationResult.VerificationStartTime;

            if (!verificationResult.IsIntegrityValid)
            {
                _logger.LogError(
                    "CRITICAL: Full chain verification FAILED! Valid: {Valid}, Invalid: {Invalid}, Missing: {Missing}",
                    verificationResult.ValidEntries,
                    verificationResult.InvalidEntries,
                    verificationResult.MissingEntries);

                await NotifyVerificationFailureAsync(verificationResult, isCritical: true);
            }
            else
            {
                _logger.LogInformation(
                    "Full chain verification PASSED. Verified {Count} entries in {Duration:F2} seconds",
                    verificationResult.TotalEntriesVerified,
                    duration.TotalSeconds);

                // Mark all entries as verified
                var chainLength = await _logIntegrityService.GetChainLengthAsync();
                if (chainLength > 0)
                {
                    await _logIntegrityService.MarkEntriesVerifiedAsync(1, chainLength);
                }
            }

            // Broadcast verification status update
            await _notificationHubContext.Clients.All.SendAsync(SignalRMethods.Notification.LogIntegrityStatus, new
            {
                verificationType = "Full",
                isValid = verificationResult.IsIntegrityValid,
                totalEntries = verificationResult.TotalEntriesVerified,
                validEntries = verificationResult.ValidEntries,
                invalidEntries = verificationResult.InvalidEntries,
                missingEntries = verificationResult.MissingEntries,
                issueCount = verificationResult.Issues.Count,
                durationSeconds = duration.TotalSeconds,
                timestamp = DateTime.UtcNow
            });

            _structuredLogging.LogBusinessOperation("LogIntegrityFullCheck", "LogIntegrityVerificationJob",
                verificationResult.IsIntegrityValid ? LogLevel.Information : LogLevel.Error,
                verificationResult.Summary,
                correlationId: correlationId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during full log integrity verification");
            _structuredLogging.LogError(ex, "LogIntegrityFullCheck", "LogIntegrityVerificationJob",
                "Error during full verification", correlationId);
            throw;
        }
    }

    /// <summary>
    /// Generates and returns a log integrity health report.
    /// Can be called on-demand for administrative review.
    /// </summary>
    [Queue("default")]
    public async Task<LogIntegrityHealthReport> GenerateHealthReportAsync()
    {
        _logger.LogInformation("Generating log integrity health report");

        try
        {
            var stats = await _logIntegrityService.GetStatisticsAsync();
            var tamperingIssues = await _logIntegrityService.DetectTamperingAsync();

            var report = new LogIntegrityHealthReport
            {
                GeneratedAt = DateTime.UtcNow,
                TotalEntries = stats.TotalEntries,
                VerifiedEntries = stats.VerifiedEntries,
                UnverifiedEntries = stats.UnverifiedEntries,
                EntriesWithErrors = stats.EntriesWithErrors,
                ChainIntegrityPercentage = stats.ChainIntegrityPercentage,
                IsChainHealthy = stats.IsChainHealthy,
                ChainStatus = stats.ChainStatus,
                OldestEntry = stats.OldestEntry,
                NewestEntry = stats.NewestEntry,
                LastVerificationTime = stats.LastVerificationTime,
                DetectedIssues = tamperingIssues,
                CriticalIssueCount = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.Critical),
                HighIssueCount = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.High),
                MediumIssueCount = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.Medium),
                LowIssueCount = tamperingIssues.Count(i => i.Severity == LogIntegrityIssueSeverity.Low)
            };

            // Determine overall health status
            if (report.CriticalIssueCount > 0)
            {
                report.OverallHealthStatus = "Critical";
                report.HealthDescription = "Critical integrity issues detected. Immediate investigation required.";
            }
            else if (report.HighIssueCount > 0)
            {
                report.OverallHealthStatus = "Warning";
                report.HealthDescription = "High-severity issues detected. Investigation recommended.";
            }
            else if (!report.IsChainHealthy)
            {
                report.OverallHealthStatus = "Degraded";
                report.HealthDescription = "Chain health is degraded. Review recommended.";
            }
            else
            {
                report.OverallHealthStatus = "Healthy";
                report.HealthDescription = "All integrity checks passed. Chain is healthy.";
            }

            return report;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating log integrity health report");
            return new LogIntegrityHealthReport
            {
                GeneratedAt = DateTime.UtcNow,
                OverallHealthStatus = "Error",
                HealthDescription = $"Failed to generate report: {ex.Message}"
            };
        }
    }

    #region Private Helper Methods

    private async Task NotifyIntegrityIssuesAsync(List<LogIntegrityIssue> issues)
    {
        var criticalCount = issues.Count(i => i.Severity == LogIntegrityIssueSeverity.Critical);
        var highCount = issues.Count(i => i.Severity == LogIntegrityIssueSeverity.High);

        var message = criticalCount > 0
            ? $"CRITICAL: {criticalCount} critical log integrity issues detected!"
            : $"WARNING: {highCount} high-severity log integrity issues detected.";

        await _notificationHubContext.Clients.All.SendAsync(SignalRMethods.Notification.SecurityAlert, new
        {
            type = "LogIntegrity",
            severity = criticalCount > 0 ? "Critical" : "High",
            message = message,
            issueCount = issues.Count,
            issues = issues.Take(5).Select(i => new
            {
                i.IssueType,
                i.Description,
                i.Severity,
                i.SequenceNumber,
                i.DetectedAt
            }),
            timestamp = DateTime.UtcNow
        });

        _logger.LogWarning("Security alert sent: {Message}", message);
    }

    private async Task NotifyVerificationFailureAsync(LogIntegrityVerificationResult result, bool isCritical = false)
    {
        var severity = isCritical ? "Critical" : "Warning";
        var message = isCritical
            ? "CRITICAL: Full chain log integrity verification FAILED!"
            : "WARNING: Log integrity verification found issues.";

        await _notificationHubContext.Clients.All.SendAsync(SignalRMethods.Notification.SecurityAlert, new
        {
            type = "LogIntegrityVerification",
            severity = severity,
            message = message,
            validEntries = result.ValidEntries,
            invalidEntries = result.InvalidEntries,
            missingEntries = result.MissingEntries,
            issueCount = result.Issues.Count,
            summary = result.Summary,
            rangeStart = result.RangeStartDate,
            rangeEnd = result.RangeEndDate,
            timestamp = DateTime.UtcNow
        });

        _logger.LogWarning("Verification failure alert sent: {Message}", message);
    }

    #endregion
}

public class LogIntegrityHealthReport
{
    public DateTime GeneratedAt { get; set; }
    public long TotalEntries { get; set; }
    public long VerifiedEntries { get; set; }
    public long UnverifiedEntries { get; set; }
    public long EntriesWithErrors { get; set; }
    public double ChainIntegrityPercentage { get; set; }
    public bool IsChainHealthy { get; set; }
    public string ChainStatus { get; set; } = "";
    public DateTime? OldestEntry { get; set; }
    public DateTime? NewestEntry { get; set; }
    public DateTime? LastVerificationTime { get; set; }
    public List<LogIntegrityIssue> DetectedIssues { get; set; } = new();
    public int CriticalIssueCount { get; set; }
    public int HighIssueCount { get; set; }
    public int MediumIssueCount { get; set; }
    public int LowIssueCount { get; set; }
    public string OverallHealthStatus { get; set; } = "";
    public string HealthDescription { get; set; } = "";
}
