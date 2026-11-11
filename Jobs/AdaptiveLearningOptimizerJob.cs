using Hangfire;
using SailNexus.Services.AdaptiveLearning;

namespace SailNexus.Jobs;

/// <summary>
/// Hangfire recurring job that runs the adaptive learning optimizer
/// across all scrapers. Cron is set from AdaptiveLearningConfiguration.OptimizationFrequency
/// (daily/weekly/monthly) by AdaptiveLearningRecurringJobScheduler — see that
/// class for the (re)registration logic.
///
/// The optimizer itself short-circuits when AutoOptimization=false so an
/// admin can disable the loop without unscheduling the job.
/// </summary>
[Queue("learning")]
public sealed class AdaptiveLearningOptimizerJob
{
    public const string JobId = "adaptive-learning-optimize-all";

    private readonly IAdaptiveLearningOptimizer _optimizer;
    private readonly ILogger<AdaptiveLearningOptimizerJob> _logger;

    public AdaptiveLearningOptimizerJob(
        IAdaptiveLearningOptimizer optimizer,
        ILogger<AdaptiveLearningOptimizerJob> logger)
    {
        _optimizer = optimizer;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task RunAsync()
    {
        var summary = await _optimizer.OptimizeAsync(scraperId: null);
        _logger.LogInformation(
            "AdaptiveLearningOptimizerJob completed: scrapersProcessed={Scrapers} changesMade={Changes}",
            summary.ScrapersProcessed, summary.ChangesMade);
    }
}

/// <summary>
/// Owns the (re)registration of <see cref="AdaptiveLearningOptimizerJob"/>
/// against the cron expression derived from
/// <c>AdaptiveLearningConfiguration.OptimizationFrequency</c>.
///
/// Called from <c>Program.cs</c> on startup, and from
/// <c>UpdateAdaptiveLearningConfigurationAsync</c> whenever the
/// configuration changes.
/// </summary>
public static class AdaptiveLearningRecurringJobScheduler
{
    public static string CronFromFrequency(string? frequency) => frequency?.ToLowerInvariant() switch
    {
        "daily" => Cron.Daily(),
        "monthly" => Cron.Monthly(),
        _ => Cron.Weekly(),
    };

    public static void Register(IRecurringJobManager manager, string? frequency)
    {
        var cron = CronFromFrequency(frequency);
        manager.AddOrUpdate<AdaptiveLearningOptimizerJob>(
            AdaptiveLearningOptimizerJob.JobId,
            job => job.RunAsync(),
            cron,
            new RecurringJobOptions { MisfireHandling = MisfireHandlingMode.Ignorable });
    }
}
