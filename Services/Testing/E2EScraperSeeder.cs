using SailNexus.Models.Scrapers;
using SailNexus.Testing.Contracts;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=500. Migration of <c>SeedScraperConfigurationsAsync</c>
/// (lines 1675-1771), <c>SeedScraperRunsAsync</c> (1772-1903), and
/// <c>SeedScraperActivityLogsAsync</c> (1904-2061) from the legacy
/// fixture.
///
/// Produces a small, complete chain — 3 configs (YachtWorld /
/// Boats.com / SailingTexas), each with one completed run and a
/// handful of activity-log lines. Enough rows for the admin
/// scraper-status page + analytics views to render with content; the
/// legacy fixture seeded ~30 rows total which is overkill for E2E.
/// </summary>
public sealed class E2EScraperSeeder : IE2EPartialSeeder
{
    public int Order => 500;

    public IReadOnlySet<E2ESeedScenario> Scenarios { get; } = new HashSet<E2ESeedScenario>
    {
        E2ESeedScenario.Default,
        E2ESeedScenario.AdminAnalytics,
        E2ESeedScenario.ScraperManagement,
    };

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        var now = ctx.Builder.UtcNow;

        // ── Configurations ───────────────────────────────────────────
        var configs = new List<ScraperConfiguration>
        {
            new()
            {
                Name = "Test Marketplace Scraper",
                Description = "Daily crawl of the test marketplace listings feed.",
                TargetUrl = "https://www.yachtworld.com/sailboats-for-sale",
                IsActive = true,
                ScheduleCron = "0 6 * * *",
                IntervalMinutes = 1440,
                BatchSize = 50,
                PageDelay = 2000,
                TimeoutSeconds = 60,
                LastRun = now.AddHours(-6),
                NextRun = now.AddHours(18),
                Status = ScraperStatus.Idle,
                SuccessfulRuns = 27,
                FailedRuns = 3,
                TotalItemsScraped = 1843,
            },
            new()
            {
                Name = "Active Scraper",
                Description = "Always-running scraper for real-time tests.",
                TargetUrl = "https://www.boats.com/sailing/",
                IsActive = true,
                ScheduleCron = "0 * * * *",
                IntervalMinutes = 60,
                BatchSize = 25,
                PageDelay = 1500,
                TimeoutSeconds = 45,
                LastRun = now.AddMinutes(-22),
                NextRun = now.AddMinutes(38),
                Status = ScraperStatus.Running,
                SuccessfulRuns = 412,
                FailedRuns = 12,
                TotalItemsScraped = 5201,
            },
            new()
            {
                Name = "Failing Scraper",
                Description = "Scraper that has been experiencing errors.",
                TargetUrl = "https://www.sailboatlistings.com/error-target",
                IsActive = true,
                ScheduleCron = "0 */3 * * *",
                IntervalMinutes = 180,
                BatchSize = 30,
                PageDelay = 2500,
                TimeoutSeconds = 75,
                LastRun = now.AddHours(-2),
                NextRun = now.AddHours(1),
                Status = ScraperStatus.Error,
                SuccessfulRuns = 12,
                FailedRuns = 8,
                TotalItemsScraped = 341,
            },
            new()
            {
                Name = "Disabled Scraper",
                Description = "Scraper currently disabled — exercises the warning/gray health indicator.",
                TargetUrl = "https://www.sailingtexas.com/",
                IsActive = false,
                ScheduleCron = "0 8 * * 1",
                IntervalMinutes = 10080,
                BatchSize = 100,
                PageDelay = 3000,
                TimeoutSeconds = 90,
                LastRun = now.AddDays(-7),
                NextRun = now,
                Status = ScraperStatus.Disabled,
                SuccessfulRuns = 4,
                FailedRuns = 1,
                TotalItemsScraped = 187,
            },
            new()
            {
                Name = "SailboatData Scraper",
                Description = "Reference fixture scraper used by view-status, view-logs, and view-run-history scenarios.",
                TargetUrl = "https://www.yachtworld.com/sailboats",
                IsActive = true,
                ScheduleCron = "0 */2 * * *",
                IntervalMinutes = 120,
                BatchSize = 40,
                PageDelay = 1800,
                TimeoutSeconds = 50,
                LastRun = now.AddMinutes(-90),
                NextRun = now.AddMinutes(30),
                Status = ScraperStatus.Running,
                SuccessfulRuns = 89,
                FailedRuns = 4,
                TotalItemsScraped = 2401,
            },
        };
        ctx.Db.ScraperConfigurations.AddRange(configs);
        await ctx.Db.SaveChangesAsync(ct);

        // ── Runs ────────────────────────────────────────────────────
        var runs = new List<ScraperRun>();
        foreach (var cfg in configs)
        {
            // Two completed runs per config — enough for run-history
            // assertions (require >= 2 rows) plus dashboard sparkline.
            var startedAt = (cfg.LastRun ?? now.AddHours(-1)).AddMinutes(-3);
            var endedAt = startedAt.AddMinutes(2.5);
            runs.Add(new ScraperRun
            {
                ScraperConfigurationId = cfg.Id,
                StartTime = startedAt,
                EndTime = endedAt,
                Status = ScraperRunStatus.Completed,
                ItemsFound = 18,
                ItemsProcessed = 18,
                ItemsAdded = 4,
                ItemsUpdated = 11,
                ItemsSkipped = 3,
                ItemsErrored = 0,
            });
            var olderStartedAt = startedAt.AddHours(-24);
            runs.Add(new ScraperRun
            {
                ScraperConfigurationId = cfg.Id,
                StartTime = olderStartedAt,
                EndTime = olderStartedAt.AddMinutes(15),
                Status = ScraperRunStatus.Completed,
                ItemsFound = 22,
                ItemsProcessed = 22,
                ItemsAdded = 6,
                ItemsUpdated = 13,
                ItemsSkipped = 3,
                ItemsErrored = 0,
            });
        }
        ctx.Db.ScraperRuns.AddRange(runs);
        await ctx.Db.SaveChangesAsync(ct);

        // ── Activity logs ───────────────────────────────────────────
        var logs = new List<ScraperActivityLog>();
        foreach (var run in runs)
        {
            var t0 = run.StartTime;
            logs.Add(new ScraperActivityLog
            {
                ScraperRunId = run.Id,
                ScraperConfigurationId = run.ScraperConfigurationId,
                Timestamp = t0,
                Phase = "discovery",
                CurrentAction = "Listing index pages",
                ProgressPercentage = 5,
                PhaseProgress = 0,
            });
            logs.Add(new ScraperActivityLog
            {
                ScraperRunId = run.Id,
                ScraperConfigurationId = run.ScraperConfigurationId,
                Timestamp = t0.AddSeconds(45),
                Phase = "extraction",
                CurrentAction = "Parsing listing detail pages",
                ProgressPercentage = 50,
                PhaseProgress = 50,
                ItemsFound = 18,
                ItemsProcessed = 9,
            });
            logs.Add(new ScraperActivityLog
            {
                ScraperRunId = run.Id,
                ScraperConfigurationId = run.ScraperConfigurationId,
                Timestamp = run.EndTime ?? t0.AddMinutes(2),
                Phase = "complete",
                CurrentAction = "Run finished",
                ProgressPercentage = 100,
                PhaseProgress = 100,
                ItemsFound = 18,
                ItemsProcessed = 18,
                ItemsSuccessful = 15,
            });
        }
        ctx.Db.ScraperActivityLogs.AddRange(logs);
        await ctx.Db.SaveChangesAsync(ct);

        // ── Project to snapshot ─────────────────────────────────────
        foreach (var cfg in configs)
        {
            snapshot.ScraperConfigurations.Add(new E2ESeededScraperConfig(
                Id: cfg.Id,
                Name: cfg.Name,
                TargetUrl: cfg.TargetUrl,
                ScraperType: "ListingFeed",
                IsActive: cfg.IsActive,
                Status: cfg.Status.ToString(),
                IntervalMinutes: cfg.IntervalMinutes,
                Description: cfg.Description,
                SuccessfulRuns: cfg.SuccessfulRuns,
                FailedRuns: cfg.FailedRuns));
        }
        foreach (var r in runs)
        {
            snapshot.ScraperRuns.Add(new E2ESeededScraperRun(
                Id: r.Id,
                ScraperConfigurationId: r.ScraperConfigurationId,
                Status: r.Status.ToString(),
                StartedAt: r.StartTime,
                CompletedAt: r.EndTime,
                ListingsFound: r.ItemsFound,
                ListingsCreated: r.ItemsAdded,
                ListingsUpdated: r.ItemsUpdated,
                ErrorMessage: r.ErrorMessage,
                Errors: r.Errors?.ToList() ?? new List<string>()));
        }
        foreach (var log in logs)
        {
            snapshot.ScraperActivityLogs.Add(new E2ESeededActivityLog(
                Id: log.Id,
                ScraperRunId: log.ScraperRunId,
                ScraperConfigurationId: log.ScraperConfigurationId,
                Level: log.Phase,
                Message: log.CurrentAction ?? string.Empty,
                LoggedAt: log.Timestamp,
                Phase: log.Phase,
                CurrentUrl: log.CurrentUrl));
        }
    }
}
