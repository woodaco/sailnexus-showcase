using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Configuration;
using SailNexus.Services.Scheduling;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Scheduling configuration (concurrency + load-balancing strategy) and the
/// realtime scheduler status snapshot (god-class split, T-0688 — formerly
/// <c>ScheduleManager.Configuration.cs</c>). Same live-store +
/// notify-python sequence as before so the concurrency gate resizes and
/// Polly policies rebuild before the call returns.
/// </summary>
public class ScheduleConfigurationManager : IScheduleConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly ISchedulingStrategyService _schedulingStrategyService;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ScheduleConfigurationManager> _logger;

    public ScheduleConfigurationManager(
        SailboatNexusContext context,
        ISchedulingStrategyService schedulingStrategyService,
        ISystemSettingsLiveStore liveStore,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ScheduleConfigurationManager> logger)
    {
        _context = context;
        _schedulingStrategyService = schedulingStrategyService;
        _liveStore = liveStore;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<SchedulingConfigurationDto> GetSchedulingConfigurationAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting scheduling configuration");

        var settings = await _context.SystemSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken)
            ?? new Models.Configuration.SystemSettings();

        return new SchedulingConfigurationDto
        {
            MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
            LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
            MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds,
            AvailableStrategies = Enum.GetNames<Models.Scheduling.LoadBalancingStrategy>()
        };
    }

    public async Task<SchedulingConfigurationDto> UpdateSchedulingConfigurationAsync(UpdateSchedulingConfigRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating scheduling configuration: MaxConcurrent={MaxConcurrent}, Strategy={Strategy}",
            request.MaxConcurrentScrapers, request.LoadBalancingStrategy);

        var settings = await _context.SystemSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken);
        if (settings == null)
        {
            settings = new Models.Configuration.SystemSettings
            {
                CreatedAt = DateTime.UtcNow
            };
            _context.SystemSettings.Add(settings);
        }

        settings.MaxConcurrentScrapers = request.MaxConcurrentScrapers;
        settings.MinDelayBetweenScrapersSeconds = request.MinDelayBetweenScrapersSeconds;
        settings.UpdatedAt = DateTime.UtcNow;

        if (Enum.TryParse<Models.Scheduling.LoadBalancingStrategy>(request.LoadBalancingStrategy, true, out var strategy))
        {
            settings.LoadBalancingStrategy = strategy;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Scheduling configuration updated: MaxConcurrent={MaxConcurrent}, Strategy={Strategy}",
            settings.MaxConcurrentScrapers, settings.LoadBalancingStrategy);

        // Publish to in-process live store so the concurrency gate resizes
        // and Polly policies rebuild before this method returns. Then notify
        // Python so the anti-bot session pool refreshes too. Without this,
        // changes from the Scheduling panel were silently ignored by the
        // gate even though the same fields written from the Debugging panel
        // (via ConfigurationManager.UpdateSystemSettingsAsync) were live.
        _liveStore.Update(settings);
        await _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return new SchedulingConfigurationDto
        {
            MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
            LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
            MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds,
            AvailableStrategies = Enum.GetNames<Models.Scheduling.LoadBalancingStrategy>()
        };
    }

    public async Task<RealtimeSchedulingStatusDto> GetRealtimeStatusAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting realtime scheduling status");

        var settings = await _context.SystemSettings.OrderBy(s => s.Id).FirstOrDefaultAsync(cancellationToken)
            ?? new Models.Configuration.SystemSettings();

        var runningJobs = await _context.ScheduledJobs
            .Where(j => j.Status == JobStatus.Running && j.JobType == JobType.Scraper && !j.IsArchived)
            .Include(j => j.ScraperConfiguration)
            .ToListAsync(cancellationToken);

        // Get all scheduled jobs to calculate pending count using pure service
        var allJobs = await _context.ScheduledJobs
            .Where(j => !j.IsArchived)
            .ToListAsync(cancellationToken);
        var pendingCount = _schedulingStrategyService.GetPendingScraperJobCount(allJobs);

        return new RealtimeSchedulingStatusDto
        {
            CurrentlyRunning = runningJobs.Count,
            MaxConcurrent = settings.MaxConcurrentScrapers,
            PendingInQueue = pendingCount,
            ActiveStrategy = settings.LoadBalancingStrategy.ToString(),
            RunningScrapers = runningJobs.Select(j => new RunningScraperInfo
            {
                JobId = j.Id,
                ScraperId = j.ScraperConfigurationId ?? 0,
                ScraperName = j.ScraperConfiguration?.Name ?? j.JobName ?? "Unknown",
                StartedAt = j.StartedTime ?? DateTime.UtcNow,
                ElapsedMinutes = (DateTime.UtcNow - (j.StartedTime ?? DateTime.UtcNow)).TotalMinutes
            }).ToList()
        };
    }
}
