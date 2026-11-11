using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Maintenance operations dispatched by the admin maintenance tab and the
/// <see cref="SystemJobExecutorService"/>'s cleanup / archive / health-check
/// system jobs (god-class split, T-0688 — formerly
/// <c>ScheduleManager.Health.cs</c> and
/// <c>ScheduleManager.JobControl.cs</c>'s <c>CleanupCompletedJobsAsync</c>).
/// </summary>
public class ScheduleMaintenanceManager : IScheduleMaintenanceManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly SailboatNexusContext _context;
    private readonly IScheduleMaintenanceService _scheduleMaintenanceService;
    private readonly ILogger<ScheduleMaintenanceManager> _logger;

    public ScheduleMaintenanceManager(
        IScheduleRepository scheduleRepository,
        SailboatNexusContext context,
        IScheduleMaintenanceService scheduleMaintenanceService,
        ILogger<ScheduleMaintenanceManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _context = context;
        _scheduleMaintenanceService = scheduleMaintenanceService;
        _logger = logger;
    }

    public async Task<int> CleanupCompletedJobsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Cleaning up completed jobs before {BeforeDate}", beforeDate);

        var deletedCount = await _scheduleRepository.CleanupCompletedJobsAsync(beforeDate);

        _logger.LogInformation("Cleaned up {DeletedCount} completed jobs", deletedCount);
        return deletedCount;
    }

    public async Task<int> ArchiveOldExecutionsAsync(int maxExecutionsPerJob = 100, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Archiving old executions (keeping max {Max} per job)", maxExecutionsPerJob);

        // Get all executions from database
        var executions = await _context.ScheduledJobExecutions.ToListAsync(cancellationToken);

        // Use pure maintenance service to identify executions to archive
        var executionsToArchive = _scheduleMaintenanceService.GetExecutionsToArchive(executions, maxExecutionsPerJob).ToList();

        if (!executionsToArchive.Any())
        {
            _logger.LogDebug("No old executions found to archive");
            return 0;
        }

        // Remove old executions
        _context.ScheduledJobExecutions.RemoveRange(executionsToArchive);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Archived {Count} old executions", executionsToArchive.Count);
        return executionsToArchive.Count;
    }

    public async Task<bool> OptimizeDatabaseAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Running database optimization");

        try
        {
            // Run database-specific optimizations
            await _context.Database.ExecuteSqlRawAsync("EXEC sp_updatestats", cancellationToken);
            _logger.LogInformation("Database statistics updated");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database optimization completed with warnings");
            return false;
        }
    }

    public async Task<ScheduleHealthStatus> CheckScheduleHealthAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Checking schedule health");

        // Get counts from database
        var activeJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Scheduled)
            .CountAsync(cancellationToken);

        var runningJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Running)
            .CountAsync(cancellationToken);

        var failedJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Failed)
            .CountAsync(cancellationToken);

        var overdueJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Scheduled && j.ScheduledTime < DateTime.UtcNow.AddMinutes(-30))
            .CountAsync(cancellationToken);

        // Use pure maintenance service for health calculation
        return _scheduleMaintenanceService.CalculateHealthStatus(activeJobCount, runningJobCount, failedJobCount, overdueJobCount);
    }

    public async Task<int> RetryFailedJobsAsync(int maxRetries = 10, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Retrying failed jobs (max {MaxRetries} retries)", maxRetries);

        // Get failed jobs from database
        var failedJobs = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Failed)
            .ToListAsync(cancellationToken);

        // Use pure maintenance service to identify jobs eligible for retry
        var jobsToRetry = _scheduleMaintenanceService.GetJobsEligibleForRetry(failedJobs, maxRetries).ToList();

        foreach (var job in jobsToRetry)
        {
            _scheduleMaintenanceService.PrepareJobForRetry(job);
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Queued {Count} jobs for retry", jobsToRetry.Count);
        return jobsToRetry.Count;
    }

    public async Task<bool> ValidateScheduleIntegrityAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Validating schedule integrity");

        // Find orphaned executions
        var orphanedExecutions = await _context.ScheduledJobExecutions
            .Where(e => !_context.ScheduledJobs.Any(j => j.Id == e.ScheduledJobId))
            .ToListAsync(cancellationToken);

        // Find scraper jobs without valid config
        var jobsWithoutConfig = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.JobType == JobType.Scraper && j.ScraperConfigurationId.HasValue)
            .Where(j => !_context.ScraperConfigurations.Any(sc => sc.Id == j.ScraperConfigurationId!.Value))
            .ToListAsync(cancellationToken);

        // Use pure maintenance service to validate
        var issues = _scheduleMaintenanceService.ValidateScheduleIntegrity(orphanedExecutions, jobsWithoutConfig);

        foreach (var issue in issues)
        {
            _logger.LogWarning("Schedule integrity issue: {Issue}", issue);
        }

        return !issues.Any();
    }

    public async Task<MaintenanceMetricsDto> GetMaintenanceMetricsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting maintenance metrics");

        // Get counts from database
        var totalJobs = await _context.ScheduledJobs.CountAsync(j => !j.IsArchived, cancellationToken);
        var activeJobs = await _context.ScheduledJobs.CountAsync(j => !j.IsArchived && j.Status == JobStatus.Scheduled, cancellationToken);
        var completedJobs = await _context.ScheduledJobs.CountAsync(j => !j.IsArchived && j.Status == JobStatus.Completed, cancellationToken);
        var failedJobs = await _context.ScheduledJobs.CountAsync(j => !j.IsArchived && j.Status == JobStatus.Failed, cancellationToken);
        var totalExecutions = await _context.ScheduledJobExecutions.CountAsync(cancellationToken);

        // Use pure maintenance service to calculate metrics
        return _scheduleMaintenanceService.CalculateMaintenanceMetrics(totalJobs, activeJobs, completedJobs, failedJobs, totalExecutions);
    }
}
