using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Data;
using SailNexus.Models.Scrapers;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Scraper-specific fixture endpoints used by the E2E
/// <c>ScraperSteps</c> + <c>FullScrapeFlowSteps</c> to seed run history,
/// look up scraper records by name, and verify counts/error details
/// without holding any in-process EF handles.
/// </summary>
public sealed partial class TestFixturesController
{
    public sealed record ScraperSummary(
        int Id,
        string Name,
        string? Description,
        string TargetUrl,
        bool IsActive,
        string Status,
        int IntervalMinutes,
        int SuccessfulRuns,
        int FailedRuns);

    [HttpGet("scrapers/by-name")]
    public async Task<IActionResult> GetScraperByName([FromQuery] string name, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var s = await ctx.ScraperConfigurations.AsNoTracking()
            .FirstOrDefaultAsync(c => c.Name == name, ct);
        if (s is null) return NotFound(new { name });
        return Ok(new ScraperSummary(
            s.Id, s.Name, s.Description, s.TargetUrl, s.IsActive,
            s.Status.ToString(), s.IntervalMinutes, s.SuccessfulRuns, s.FailedRuns));
    }

    [HttpGet("scrapers")]
    public async Task<IActionResult> ListScrapers([FromQuery] bool? activeOnly, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var q = ctx.ScraperConfigurations.AsNoTracking().AsQueryable();
        if (activeOnly == true) q = q.Where(s => s.IsActive);
        var rows = await q.Select(s => new ScraperSummary(
            s.Id, s.Name, s.Description, s.TargetUrl, s.IsActive,
            s.Status.ToString(), s.IntervalMinutes, s.SuccessfulRuns, s.FailedRuns))
            .ToListAsync(ct);
        return Ok(rows);
    }

    public sealed record ScraperRunSummary(
        int Id,
        int ScraperConfigurationId,
        string Status,
        DateTime StartTime,
        DateTime? EndTime,
        int ItemsFound,
        int ItemsProcessed,
        int ItemsAdded,
        int ItemsUpdated,
        int ItemsSkipped,
        int ItemsErrored,
        string? ErrorMessage,
        IReadOnlyList<string> Errors);

    [HttpGet("scrapers/{id:int}/runs")]
    public async Task<IActionResult> GetScraperRuns(int id, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var rows = await ctx.ScraperRuns.AsNoTracking()
            .Where(r => r.ScraperConfigurationId == id)
            .OrderByDescending(r => r.StartTime)
            .ToListAsync(ct);
        return Ok(rows.Select(r => new ScraperRunSummary(
            r.Id, r.ScraperConfigurationId, r.Status.ToString(),
            r.StartTime, r.EndTime, r.ItemsFound, r.ItemsProcessed,
            r.ItemsAdded, r.ItemsUpdated, r.ItemsSkipped, r.ItemsErrored,
            r.ErrorMessage, r.Errors?.ToList() ?? new List<string>())));
    }

    public sealed record ActivityLogSummary(
        int Id,
        int ScraperConfigurationId,
        int ScraperRunId,
        DateTime Timestamp,
        string? Phase,
        string? CurrentUrl,
        string? CurrentAction);

    [HttpGet("scrapers/{id:int}/activity-logs")]
    public async Task<IActionResult> GetScraperActivityLogs(
        int id, [FromQuery] string? phase, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var q = ctx.ScraperActivityLogs.AsNoTracking()
            .Where(l => l.ScraperConfigurationId == id);
        if (!string.IsNullOrEmpty(phase)) q = q.Where(l => l.Phase == phase);
        var rows = await q.OrderByDescending(l => l.Timestamp).ToListAsync(ct);
        return Ok(rows.Select(r => new ActivityLogSummary(
            r.Id, r.ScraperConfigurationId, r.ScraperRunId, r.Timestamp,
            r.Phase, r.CurrentUrl, r.CurrentAction)));
    }

    public sealed record SeedScraperRunsBody(
        int ScraperConfigurationId,
        bool EnsureCompletedRun,
        bool EnsureRunHistory,
        bool EnsureFailedRun);

    /// <summary>
    /// Idempotent helper that ensures a scraper has the run rows the
    /// E2E suite expects. Used by ScraperSteps/FullScrapeFlowSteps when
    /// the seeded data isn't sufficient (e.g., InMemory provider key
    /// tracking quirks in the legacy in-process mode left no rows for
    /// some scenarios).
    /// </summary>
    [HttpPost("scrapers/seed-runs")]
    public async Task<IActionResult> SeedScraperRuns(
        [FromBody] SeedScraperRunsBody body, CancellationToken ct)
    {
        if (!IsEnabled()) return GateFailure();
        await using var scope = _services.CreateAsyncScope();
        var ctx = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var cfg = await ctx.ScraperConfigurations.FindAsync(new object?[] { body.ScraperConfigurationId }, ct);
        if (cfg is null) return NotFound(new { body.ScraperConfigurationId });

        var added = 0;
        if (body.EnsureCompletedRun || body.EnsureRunHistory)
        {
            var hasCompleted = await ctx.ScraperRuns.AnyAsync(
                r => r.ScraperConfigurationId == cfg.Id && r.Status == ScraperRunStatus.Completed, ct);
            if (!hasCompleted)
            {
                ctx.ScraperRuns.Add(new ScraperRun
                {
                    ScraperConfigurationId = cfg.Id,
                    StartTime = DateTime.UtcNow.AddMinutes(-12),
                    EndTime = DateTime.UtcNow,
                    Status = ScraperRunStatus.Completed,
                    ItemsFound = 156,
                    ItemsProcessed = 150,
                    ItemsAdded = 42,
                    ItemsUpdated = 98,
                    ItemsSkipped = 10,
                    ItemsErrored = 0,
                    HttpRequests = 312,
                    HttpErrors = 0,
                    BytesDownloaded = 4_500_000,
                    AverageResponseTime = 245.5,
                    Errors = new List<string>(),
                    LogOutput = "E2E seeded completed run",
                });
                added++;
            }
        }
        if (body.EnsureRunHistory)
        {
            var olderCount = await ctx.ScraperRuns.CountAsync(
                r => r.ScraperConfigurationId == cfg.Id, ct);
            if (olderCount < 2)
            {
                ctx.ScraperRuns.Add(new ScraperRun
                {
                    ScraperConfigurationId = cfg.Id,
                    StartTime = DateTime.UtcNow.AddDays(-1),
                    EndTime = DateTime.UtcNow.AddDays(-1).AddMinutes(25),
                    Status = ScraperRunStatus.Completed,
                    ItemsFound = 342,
                    ItemsProcessed = 340,
                    ItemsAdded = 87,
                    ItemsUpdated = 245,
                    ItemsSkipped = 8,
                    ItemsErrored = 2,
                    HttpRequests = 684,
                    HttpErrors = 2,
                    BytesDownloaded = 12_000_000,
                    AverageResponseTime = 185.2,
                    Errors = new List<string>
                    {
                        "Parse error on listing #9821: Invalid price format '$TBD'",
                        "HTTP 429 on /page/12: Rate limit exceeded (retried successfully)",
                    },
                    LogOutput = "E2E seeded older completed run",
                });
                added++;
            }
        }
        if (body.EnsureFailedRun)
        {
            var failedRun = await ctx.ScraperRuns.FirstOrDefaultAsync(
                r => r.ScraperConfigurationId == cfg.Id && r.Status == ScraperRunStatus.Failed, ct);
            if (failedRun is null)
            {
                failedRun = new ScraperRun
                {
                    ScraperConfigurationId = cfg.Id,
                    StartTime = DateTime.UtcNow.AddHours(-3),
                    EndTime = DateTime.UtcNow.AddHours(-3).AddMinutes(2),
                    Status = ScraperRunStatus.Failed,
                    ItemsFound = 12,
                    ItemsProcessed = 4,
                    ItemsAdded = 0,
                    ItemsUpdated = 0,
                    ItemsErrored = 4,
                    ErrorMessage = "Cloudflare challenge could not be solved",
                    Errors = new List<string> { "FlareSolverr returned challenge=true after 3 retries" },
                    LogOutput = "E2E seeded failed run",
                };
                ctx.ScraperRuns.Add(failedRun);
                cfg.FailedRuns = Math.Max(cfg.FailedRuns, 1);
                added++;
                // Persist the run first so its Identity-generated Id is available
                // for the activity-log FK below (ScraperRunId is a required FK
                // with cascade delete — it cannot point at a non-existent row).
                await ctx.SaveChangesAsync(ct);
            }

            // Also seed an error activity log so /activity-logs?phase=error returns rows
            var hasErrorLog = await ctx.ScraperActivityLogs.AnyAsync(
                l => l.ScraperConfigurationId == cfg.Id && l.Phase == "error", ct);
            if (!hasErrorLog)
            {
                ctx.ScraperActivityLogs.Add(new ScraperActivityLog
                {
                    ScraperConfigurationId = cfg.Id,
                    ScraperRunId = failedRun.Id,
                    Timestamp = DateTime.UtcNow.AddHours(-3),
                    Phase = "error",
                    CurrentAction = "Parse error on listing #9821",
                    CurrentUrl = "https://example.com/boats/9821",
                    ProgressPercentage = 42,
                });
            }
        }
        await ctx.SaveChangesAsync(ct);
        return Ok(new { added });
    }
}
