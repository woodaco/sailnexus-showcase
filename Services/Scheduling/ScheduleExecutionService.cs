using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Scrapers;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for job execution logic.
/// No DbContext or Repository dependencies - receives all data as parameters.
/// External service calls (Python scraper) are made here.
/// </summary>
public class ScheduleExecutionService : IScheduleExecutionService
{
    private readonly IPythonScraperCrawl4AiSessionService _pythonScraperService;
    private readonly ISystemJobExecutorService _systemJobExecutorService;
    private readonly ILogger<ScheduleExecutionService> _logger;

    public ScheduleExecutionService(
        IPythonScraperCrawl4AiSessionService pythonScraperService,
        ISystemJobExecutorService systemJobExecutorService,
        ILogger<ScheduleExecutionService> logger)
    {
        _pythonScraperService = pythonScraperService;
        _systemJobExecutorService = systemJobExecutorService;
        _logger = logger;
    }

    public async Task<JobExecutionResult> ExecuteJobAsync(
        ScheduledJob job,
        ScraperConfiguration? scraperConfig,
        CancellationToken cancellationToken = default)
    {
        var startTime = DateTime.UtcNow;
        var result = new JobExecutionResult();

        try
        {
            // Check if this is a System Job
            if (job.IsSystemJob || job.JobType == JobType.System)
            {
                _logger.LogInformation("Executing system job {JobId}, Type: {SystemJobType}",
                    job.Id, job.SystemJobType);

                result.Success = await _systemJobExecutorService.ExecuteSystemJobAsync(
                    job.SystemJobType,
                    job.SystemJobParameters);

                if (result.Success)
                {
                    result.Message = $"System job {job.SystemJobType} completed successfully";
                    _logger.LogInformation("System job {JobId} ({SystemJobType}) completed successfully",
                        job.Id, job.SystemJobType);
                }
                else
                {
                    result.ErrorMessage = $"System job {job.SystemJobType} returned failure";
                    _logger.LogWarning("System job {JobId} failed: {Error}", job.Id, result.ErrorMessage);
                }
            }
            else
            {
                // Scraper job
                if (job.ScraperConfigurationId <= 0 || scraperConfig == null)
                {
                    result.Success = false;
                    result.ErrorMessage = $"Job {job.Id} has no valid scraper configuration";
                    _logger.LogWarning(result.ErrorMessage);
                    return result;
                }

                if (string.IsNullOrEmpty(scraperConfig.TargetUrl))
                {
                    result.Success = false;
                    result.ErrorMessage = "Scraper has no target URL configured";
                    _logger.LogWarning(result.ErrorMessage);
                    return result;
                }

                _logger.LogInformation("Executing scraper {ScraperId} for job {JobId}, URL: {Url}",
                    scraperConfig.Id, job.Id, scraperConfig.TargetUrl);

                // Call Python scraper - this is external system interaction
                result.Success = await _pythonScraperService.StartCrawl4AiJobAsync(
                    scraperConfig.Id,
                    scraperConfig,
                    new List<string> { scraperConfig.TargetUrl });

                if (result.Success)
                {
                    result.Message = $"Successfully executed scraper job for {scraperConfig.TargetUrl}";
                    _logger.LogInformation("Scraper job {JobId} completed successfully", job.Id);
                }
                else
                {
                    result.ErrorMessage = "Python scraper returned failure";
                    _logger.LogWarning("Scraper job {JobId} failed: {Error}", job.Id, result.ErrorMessage);
                }
            }
        }
        catch (Exception ex)
        {
            result.Success = false;
            result.ErrorMessage = ex.Message;
            _logger.LogError(ex, "Error executing job {JobId}", job.Id);
        }

        result.CompletedAt = DateTime.UtcNow;
        result.DurationSeconds = (DateTime.UtcNow - startTime).TotalSeconds;

        return result;
    }

    public ScheduledJobExecution CreateExecutionRecord(int scheduledJobId)
    {
        return new ScheduledJobExecution
        {
            ScheduledJobId = scheduledJobId,
            StartedAt = DateTime.UtcNow,
            Status = JobStatus.Running,
            CreatedDate = DateTime.UtcNow
        };
    }

    public ScheduledJobExecution CompleteExecution(
        ScheduledJobExecution execution,
        bool success,
        string? result = null,
        string? errorMessage = null)
    {
        execution.CompletedAt = DateTime.UtcNow;
        execution.Status = success ? JobStatus.Completed : JobStatus.Failed;
        execution.Result = result;
        execution.ErrorMessage = errorMessage;
        execution.DurationSeconds = (execution.CompletedAt.Value - execution.StartedAt).TotalSeconds;

        return execution;
    }

    public ScheduledJobExecution CancelExecution(ScheduledJobExecution execution)
    {
        if (execution.IsCompleted)
        {
            return execution;
        }

        execution.CompletedAt = DateTime.UtcNow;
        execution.Status = JobStatus.Cancelled;
        execution.DurationSeconds = (execution.CompletedAt.Value - execution.StartedAt).TotalSeconds;

        return execution;
    }

    public bool IsJobRunning(IEnumerable<ScheduledJobExecution> executions)
    {
        return executions.Any(e => e.Status == JobStatus.Running);
    }

    public TimeSpan EstimateDuration(IEnumerable<ScheduledJobExecution> executions)
    {
        var completedExecutions = executions
            .Where(e => e.DurationSeconds.HasValue && e.Status == JobStatus.Completed)
            .ToList();

        if (!completedExecutions.Any())
        {
            return TimeSpan.FromMinutes(5); // Default to 5 minutes
        }

        var averageDuration = completedExecutions.Average(e => e.DurationSeconds!.Value);
        return TimeSpan.FromSeconds(averageDuration > 0 ? averageDuration : 300);
    }

    public IEnumerable<ScheduledJobExecution> GetActiveExecutions(IEnumerable<ScheduledJobExecution> executions)
    {
        return executions.Where(e => e.Status == JobStatus.Running);
    }

    public IEnumerable<ScheduledJobExecution> GetStaleExecutions(
        IEnumerable<ScheduledJobExecution> executions,
        int maxRunningMinutes)
    {
        var staleThreshold = DateTime.UtcNow.AddMinutes(-maxRunningMinutes);
        return executions
            .Where(e => e.Status == JobStatus.Running && e.StartedAt < staleThreshold);
    }
}
