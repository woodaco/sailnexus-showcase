using SailNexus.Jobs;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Boats;
using SailNexus.Services.Scheduling.BackgroundJobs;
using System.Text.Json;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Service that executes system maintenance jobs based on their type
/// </summary>
public class SystemJobExecutorService : ISystemJobExecutorService
{
    // Reporting/cleanup windows for scheduled system jobs.
    private const int DailyAnalyticsLookbackDays = 1;
    private const int WeeklyAnalyticsLookbackDays = 7;
    private const int CompletedJobRetentionDays = 30;

    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SystemJobExecutorService> _logger;

    public SystemJobExecutorService(
        IServiceProvider serviceProvider,
        ILogger<SystemJobExecutorService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<bool> ExecuteSystemJobAsync(SystemJobType systemJobType, string? parameters = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Executing system job: {JobType}", systemJobType);

        try
        {
            var paramDict = !string.IsNullOrEmpty(parameters)
                ? JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(parameters)
                : new Dictionary<string, JsonElement>();

            using var scope = _serviceProvider.CreateScope();

            switch (systemJobType)
            {
                case SystemJobType.Geocoding:
                    return await ExecuteGeocodingJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.DailyAnalytics:
                    return await ExecuteDailyAnalyticsJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.WeeklyAnalytics:
                    return await ExecuteWeeklyAnalyticsJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.ScheduleCleanup:
                    return await ExecuteScheduleCleanupJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.StatisticsRecalc:
                    return await ExecuteStatisticsRecalcJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.StaleRunCleanup:
                    return await ExecuteStaleRunCleanupJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.OldJobCleanup:
                    return await ExecuteOldJobCleanupJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.BatchEnrichment:
                    return await ExecuteBatchEnrichmentJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.ImageMaintenance:
                    return await ExecuteImageMaintenanceJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.ImageProcessing:
                    return await ExecuteImageProcessingJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.FeedbackLearning:
                    return await ExecuteFeedbackLearningJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.MaintenanceCleanup:
                    return await ExecuteMaintenanceCleanupJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.ArchiveExecutions:
                    return await ExecuteArchiveExecutionsJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.OptimizeDatabase:
                    return await ExecuteOptimizeDatabaseJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.ScheduleHealthCheck:
                    return await ExecuteScheduleHealthCheckJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.RetryFailedJobs:
                    return await ExecuteRetryFailedJobsJobAsync(scope.ServiceProvider, paramDict, cancellationToken);

                case SystemJobType.DailyScheduleAnalytics:
                    return await ExecuteDailyScheduleAnalyticsJobAsync(scope.ServiceProvider, cancellationToken);

                case SystemJobType.WeeklyCapacityReport:
                    return await ExecuteWeeklyCapacityReportJobAsync(scope.ServiceProvider, cancellationToken);

                default:
                    _logger.LogWarning("Unknown system job type: {JobType}", systemJobType);
                    return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing system job {JobType}", systemJobType);
            return false;
        }
    }

    private async Task<bool> ExecuteGeocodingJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var job = services.GetRequiredService<GeocodingBackgroundJob>();
        var batchSize = GetIntParameter(parameters, "batchSize", 50);
        await job.GeocodeBoatsWithMissingCoordinatesAsync(batchSize);
        return true;
    }

    private async Task<bool> ExecuteDailyAnalyticsJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var analyticsManager = services.GetRequiredService<IScheduleAnalyticsManager>();
        var fromDate = DateTime.UtcNow.AddDays(-DailyAnalyticsLookbackDays);
        var toDate = DateTime.UtcNow;
        var report = await analyticsManager.GenerateAnalyticsReportAsync(fromDate, toDate);
        _logger.LogInformation("DailyAnalytics system job completed - generated report for {FromDate} to {ToDate}", fromDate, toDate);
        return true;
    }

    private async Task<bool> ExecuteWeeklyAnalyticsJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var analyticsManager = services.GetRequiredService<IScheduleAnalyticsManager>();
        var fromDate = DateTime.UtcNow.AddDays(-WeeklyAnalyticsLookbackDays);
        var toDate = DateTime.UtcNow;
        var report = await analyticsManager.GenerateAnalyticsReportAsync(fromDate, toDate);
        _logger.LogInformation("WeeklyAnalytics system job completed - generated report for {FromDate} to {ToDate}", fromDate, toDate);
        return true;
    }

    private async Task<bool> ExecuteScheduleCleanupJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var cutoffDate = DateTime.UtcNow.AddDays(-CompletedJobRetentionDays);
        var deletedCount = await maintenanceManager.CleanupCompletedJobsAsync(cutoffDate);
        _logger.LogInformation("ScheduleCleanup system job completed - cleaned up {DeletedCount} completed jobs older than {CutoffDate}", deletedCount, cutoffDate);
        return true;
    }

    private async Task<bool> ExecuteStatisticsRecalcJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var analyticsManager = services.GetRequiredService<IScheduleAnalyticsManager>();
        var stats = await analyticsManager.GetScheduleStatisticsAsync();
        _logger.LogInformation("StatisticsRecalc system job completed - recalculated statistics: {TotalJobs} total jobs", stats.TotalJobs);
        return true;
    }

    private async Task<bool> ExecuteStaleRunCleanupJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var job = services.GetRequiredService<StaleRunCleanupJob>();
        await job.CleanupStaleRunsAsync();
        return true;
    }

    private async Task<bool> ExecuteOldJobCleanupJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var maintenance = services.GetRequiredService<IBackgroundJobMaintenance>();
        var daysToKeep = GetIntParameter(parameters, "daysToKeep", 7);
        await maintenance.CleanupOldJobsAsync(daysToKeep);
        return true;
    }

    private async Task<bool> ExecuteBatchEnrichmentJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var maintenance = services.GetRequiredService<IBackgroundJobMaintenance>();
        await maintenance.EnrichPendingBoatsAsync();
        return true;
    }

    private async Task<bool> ExecuteImageMaintenanceJobAsync(IServiceProvider services, CancellationToken ct)
    {
        // Image maintenance now handled via content-addressable storage
        // No cleanup needed - orphaned images are naturally deduplicated
        var imageStorage = services.GetRequiredService<SailNexus.Services.Boats.ContentStorage.IContentAddressableImageAdmin>();
        var stats = await imageStorage.GetStorageStatsAsync();
        _logger.LogInformation("Image storage stats: {TotalFiles} files, {TotalBytes} bytes",
            stats.TotalFiles, stats.TotalSizeBytes);
        return true;
    }

    private async Task<bool> ExecuteImageProcessingJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var job = services.GetRequiredService<ListingImageProcessingJob>();
        var boatListingId = GetIntParameter(parameters, "boatListingId", 0);
        if (boatListingId > 0)
        {
            await job.ProcessListingImagesAsync(boatListingId);
        }
        return true;
    }

    private async Task<bool> ExecuteFeedbackLearningJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var job = services.GetRequiredService<ExtractionFeedbackLearningJob>();
        await job.ProcessPendingRejectionFeedbacksAsync();
        return true;
    }

    private async Task<bool> ExecuteMaintenanceCleanupJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var daysToKeep = GetIntParameter(parameters, "daysToKeep", 30);
        var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);
        var deletedCount = await maintenanceManager.CleanupCompletedJobsAsync(cutoffDate);
        _logger.LogInformation("MaintenanceCleanup system job completed - cleaned up {DeletedCount} completed jobs older than {DaysToKeep} days", deletedCount, daysToKeep);
        return true;
    }

    private async Task<bool> ExecuteArchiveExecutionsJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var maxPerJob = GetIntParameter(parameters, "maxExecutionsPerJob", 100);
        var archivedCount = await maintenanceManager.ArchiveOldExecutionsAsync(maxPerJob);
        _logger.LogInformation("ArchiveExecutions system job completed - archived {ArchivedCount} old executions (max {MaxPerJob} per job)", archivedCount, maxPerJob);
        return true;
    }

    private async Task<bool> ExecuteOptimizeDatabaseJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var optimized = await maintenanceManager.OptimizeDatabaseAsync();
        _logger.LogInformation("OptimizeDatabase system job completed - optimization result: {Result}", optimized);
        return optimized;
    }

    private async Task<bool> ExecuteScheduleHealthCheckJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var health = await maintenanceManager.CheckScheduleHealthAsync();
        _logger.LogInformation("ScheduleHealthCheck system job completed - health status: {HealthStatus}", health);
        return true;
    }

    private async Task<bool> ExecuteRetryFailedJobsJobAsync(IServiceProvider services, Dictionary<string, JsonElement>? parameters, CancellationToken ct)
    {
        var maintenanceManager = services.GetRequiredService<IScheduleMaintenanceManager>();
        var maxRetries = GetIntParameter(parameters, "maxRetries", 10);
        var retriedCount = await maintenanceManager.RetryFailedJobsAsync(maxRetries);
        _logger.LogInformation("RetryFailedJobs system job completed - retried {RetriedCount} failed jobs (max {MaxRetries})", retriedCount, maxRetries);
        return true;
    }

    private async Task<bool> ExecuteDailyScheduleAnalyticsJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var reportingManager = services.GetRequiredService<IScheduleReportingManager>();
        var fromDate = DateTime.UtcNow.AddDays(-1);
        var toDate = DateTime.UtcNow;
        var analytics = await reportingManager.GenerateScheduleAnalyticsAsync(fromDate, toDate);
        _logger.LogInformation("DailyScheduleAnalytics system job completed - generated analytics for {FromDate} to {ToDate}", fromDate, toDate);
        return true;
    }

    private async Task<bool> ExecuteWeeklyCapacityReportJobAsync(IServiceProvider services, CancellationToken ct)
    {
        var reportingManager = services.GetRequiredService<IScheduleReportingManager>();
        var report = await reportingManager.GenerateCapacityPlanningReportAsync(DateTime.UtcNow.AddDays(7));
        _logger.LogInformation("WeeklyCapacityReport system job completed - generated capacity planning report");
        return true;
    }

    private static int GetIntParameter(Dictionary<string, JsonElement>? parameters, string key, int defaultValue)
    {
        if (parameters == null || !parameters.TryGetValue(key, out var element))
            return defaultValue;

        return element.ValueKind == JsonValueKind.Number ? element.GetInt32() : defaultValue;
    }

    public string GetDefaultCronExpression(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.Geocoding => "0 */6 * * *",           // Every 6 hours

            SystemJobType.DailyAnalytics => "0 2 * * *",        // Daily at 2 AM
            SystemJobType.WeeklyAnalytics => "0 3 * * 1",       // Monday at 3 AM
            SystemJobType.ScheduleCleanup => "0 4 * * *",       // Daily at 4 AM
            SystemJobType.StatisticsRecalc => "0 1 * * 0",      // Sunday at 1 AM
            SystemJobType.StaleRunCleanup => "*/5 * * * *",     // Every 5 minutes
            SystemJobType.OldJobCleanup => "0 3 * * *",         // Daily at 3 AM
            SystemJobType.BatchEnrichment => "0 */2 * * *",     // Every 2 hours
            SystemJobType.ImageMaintenance => "0 5 * * *",      // Daily at 5 AM
            SystemJobType.ImageProcessing => "*/30 * * * *",    // Every 30 minutes
            SystemJobType.FeedbackLearning => "0 * * * *",       // Every hour
            SystemJobType.MaintenanceCleanup => "0 3 * * *",     // Daily at 3 AM
            SystemJobType.ArchiveExecutions => "0 2 * * 0",      // Weekly Sunday at 2 AM
            SystemJobType.OptimizeDatabase => "0 4 * * 0",       // Weekly Sunday at 4 AM
            SystemJobType.ScheduleHealthCheck => "0 */6 * * *",  // Every 6 hours
            SystemJobType.RetryFailedJobs => "0 */2 * * *",      // Every 2 hours
            SystemJobType.DailyScheduleAnalytics => "0 0 * * *", // Daily at midnight
            SystemJobType.WeeklyCapacityReport => "0 6 * * 1",   // Weekly Monday at 6 AM
            _ => "0 0 * * *"                                     // Default: daily at midnight
        };
    }

    public string GetDefaultDescription(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.Geocoding => "Geocodes boat listings with missing coordinates using Nominatim API",

            SystemJobType.DailyAnalytics => "Generates daily schedule analytics and performance reports",
            SystemJobType.WeeklyAnalytics => "Generates weekly schedule analytics summary with optimization suggestions",
            SystemJobType.ScheduleCleanup => "Cleans up orphaned schedule records and resolved conflicts",
            SystemJobType.StatisticsRecalc => "Recalculates job statistics for all scheduled jobs",
            SystemJobType.StaleRunCleanup => "Cleans up stale scraper runs that have no heartbeat",
            SystemJobType.OldJobCleanup => "Removes old scraper job history to prevent database bloat",
            SystemJobType.BatchEnrichment => "Enriches pending boat listings with additional data",
            SystemJobType.ImageMaintenance => "Cleans up orphaned images and optimizes storage",
            SystemJobType.ImageProcessing => "Processes and optimizes listing images",
            SystemJobType.FeedbackLearning => "Processes extraction rejection feedback for adaptive learning and rule generation",
            SystemJobType.MaintenanceCleanup => "Cleans up completed jobs older than the configured retention period",
            SystemJobType.ArchiveExecutions => "Archives old job executions to limit history per job",
            SystemJobType.OptimizeDatabase => "Optimizes database performance with UPDATE STATISTICS and index maintenance",
            SystemJobType.ScheduleHealthCheck => "Checks scheduling system health and logs any issues",
            SystemJobType.RetryFailedJobs => "Automatically retries eligible failed jobs",
            SystemJobType.DailyScheduleAnalytics => "Generates daily schedule analytics and performance reports",
            SystemJobType.WeeklyCapacityReport => "Generates weekly capacity planning report with bottleneck predictions",
            _ => "System maintenance job"
        };
    }

    public string GetDefaultJobName(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.Geocoding => "Geocode Boat Listings",

            SystemJobType.DailyAnalytics => "Generate Daily Analytics",
            SystemJobType.WeeklyAnalytics => "Generate Weekly Analytics",
            SystemJobType.ScheduleCleanup => "Schedule Cleanup",
            SystemJobType.StatisticsRecalc => "Recalculate Statistics",
            SystemJobType.StaleRunCleanup => "Stale Run Cleanup",
            SystemJobType.OldJobCleanup => "Old Job Cleanup",
            SystemJobType.BatchEnrichment => "Batch Enrichment",
            SystemJobType.ImageMaintenance => "Image Maintenance",
            SystemJobType.ImageProcessing => "Image Processing",
            SystemJobType.FeedbackLearning => "Feedback Learning",
            SystemJobType.MaintenanceCleanup => "Maintenance Cleanup",
            SystemJobType.ArchiveExecutions => "Archive Executions",
            SystemJobType.OptimizeDatabase => "Optimize Database",
            SystemJobType.ScheduleHealthCheck => "Schedule Health Check",
            SystemJobType.RetryFailedJobs => "Retry Failed Jobs",
            SystemJobType.DailyScheduleAnalytics => "Daily Schedule Analytics",
            SystemJobType.WeeklyCapacityReport => "Weekly Capacity Report",
            _ => "System Job"
        };
    }

    public JobPriority GetDefaultPriority(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.StaleRunCleanup => JobPriority.High,      // Critical for system health

            SystemJobType.Geocoding => JobPriority.Normal,          // User-facing (maps)
            SystemJobType.BatchEnrichment => JobPriority.Normal,    // Data quality
            SystemJobType.DailyAnalytics => JobPriority.Low,        // Reporting
            SystemJobType.WeeklyAnalytics => JobPriority.Low,       // Reporting
            SystemJobType.ScheduleCleanup => JobPriority.Low,       // Maintenance
            SystemJobType.StatisticsRecalc => JobPriority.Low,      // Maintenance
            SystemJobType.OldJobCleanup => JobPriority.Low,         // Maintenance
            SystemJobType.ImageMaintenance => JobPriority.Low,      // Maintenance
            SystemJobType.ImageProcessing => JobPriority.Low,       // Background
            SystemJobType.FeedbackLearning => JobPriority.Normal,  // Learning is important
            SystemJobType.MaintenanceCleanup => JobPriority.Low,   // Maintenance
            SystemJobType.ArchiveExecutions => JobPriority.Low,    // Maintenance
            SystemJobType.OptimizeDatabase => JobPriority.Low,     // Maintenance
            SystemJobType.ScheduleHealthCheck => JobPriority.Normal, // Health monitoring
            SystemJobType.RetryFailedJobs => JobPriority.Normal,   // Recovery
            SystemJobType.DailyScheduleAnalytics => JobPriority.Low, // Reporting
            SystemJobType.WeeklyCapacityReport => JobPriority.Low, // Reporting
            _ => JobPriority.Normal
        };
    }

    public int GetEstimatedDurationMinutes(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.Geocoding => 10,          // Rate-limited API calls

            SystemJobType.DailyAnalytics => 5,      // Analytics generation
            SystemJobType.WeeklyAnalytics => 10,    // More extensive analytics
            SystemJobType.ScheduleCleanup => 2,     // Quick cleanup
            SystemJobType.StatisticsRecalc => 5,    // Database calculations
            SystemJobType.StaleRunCleanup => 1,     // Very quick
            SystemJobType.OldJobCleanup => 2,       // Quick cleanup
            SystemJobType.BatchEnrichment => 30,    // Can take time for many boats
            SystemJobType.ImageMaintenance => 15,   // File system operations
            SystemJobType.ImageProcessing => 20,    // Image processing
            SystemJobType.FeedbackLearning => 5,    // Pattern analysis
            SystemJobType.MaintenanceCleanup => 5,  // Database cleanup
            SystemJobType.ArchiveExecutions => 10,  // Archival operations
            SystemJobType.OptimizeDatabase => 15,   // Database optimization
            SystemJobType.ScheduleHealthCheck => 2, // Quick health check
            SystemJobType.RetryFailedJobs => 5,     // Retry operations
            SystemJobType.DailyScheduleAnalytics => 5, // Analytics generation
            SystemJobType.WeeklyCapacityReport => 10, // Capacity analysis
            _ => 5
        };
    }
}
