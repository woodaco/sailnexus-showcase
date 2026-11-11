using Hangfire;
using Hangfire.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Scrapers;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Live "what's broken right now" aggregator for /admin/incidents.
///
/// No persistence — every incident is derived on-read from the authoritative
/// source (Hangfire failed-jobs, scraper-run rows, etc.). That way the
/// incidents view never drifts from reality: if the underlying job is
/// retried or the run progresses, the incident disappears on the next
/// refresh.
///
/// Read-only and idempotent. Acknowledgement / resolve workflow would need
/// a persisted incident table — deliberately deferred until we have a
/// concrete use-case beyond "I looked at this".
/// </summary>
// W10-5: incidents is observability (operations sees state, doesn't mutate).
// Per the admin role matrix in PolicyNames.cs, observability surfaces are
// guarded by Moderator, not Support (which is the customer-service role).
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
[ApiController]
[Route("api/admin/incidents")]
[Produces("application/json")]
public sealed class AdminIncidentsController : ControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly ILogger<AdminIncidentsController> _logger;

    public AdminIncidentsController(
        SailboatNexusContext db,
        ILogger<AdminIncidentsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<IncidentsResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IncidentsResponseDto>>> List(
        [FromQuery] string? severity,
        [FromQuery] int limit = 100,
        CancellationToken ct = default)
    {
        if (limit < 1) limit = 1;
        if (limit > 500) limit = 500;

        var bucket = new List<IncidentDto>();
        var now = DateTime.UtcNow;

        // 1. Hangfire failed jobs in the last 24h. Each failed job is one
        // incident — the operator triage path is "open SystemJobs detail
        // drawer → fix args → retry".
        await Task.Run(() => CollectHangfireFailedJobs(bucket, now), ct).ConfigureAwait(false);

        // 2. Stuck scraper runs: still Running but heartbeat / start is old
        // enough that the worker has almost certainly crashed without
        // surfacing a terminal status.
        await CollectStuckRunsAsync(bucket, now, ct).ConfigureAwait(false);

        // 3. Cancellation requests that the worker never honored.
        await CollectStuckCancellationsAsync(bucket, now, ct).ConfigureAwait(false);

        // Severity filter (post-collection so each source can produce all
        // levels without bespoke filter wiring).
        var selectedSeverities = ParseSeverityFilter(severity);
        if (selectedSeverities is not null)
        {
            bucket = bucket.Where(i => selectedSeverities.Contains(i.Severity)).ToList();
        }

        var ordered = bucket
            .OrderBy(i => SeverityRank(i.Severity))
            .ThenByDescending(i => i.OpenedAt)
            .Take(limit)
            .ToList();

        var summary = new IncidentSeverityCountsDto
        {
            Critical = bucket.Count(i => i.Severity == IncidentSeverity.Critical),
            Warning = bucket.Count(i => i.Severity == IncidentSeverity.Warning),
            Info = bucket.Count(i => i.Severity == IncidentSeverity.Info),
        };

        var response = new IncidentsResponseDto
        {
            Incidents = ordered,
            TotalCount = bucket.Count,
            Counts = summary,
            GeneratedAt = now
        };
        return Ok(ApiResponse<IncidentsResponseDto>.Ok(response));
    }

    private void CollectHangfireFailedJobs(List<IncidentDto> bucket, DateTime now)
    {
        try
        {
            var storage = JobStorage.Current;
            if (storage == null) return;
            var api = storage.GetMonitoringApi();
            var failed = api.FailedJobs(0, 100);

            // W10-6: severity is driven by repetition within a window, not by
            // age (older ≠ more severe — older just means stale). Group the
            // failed jobs in the last hour by their failure signature
            // (method + exception type) and rank Info/Warning/Critical by
            // how many times that signature has fired in the window.
            //
            //   1 failure in 1h        → Info
            //   3+ failures in 1h      → Warning
            //   10+ failures in 1h     → Critical
            //
            // Outside the 1h window the incident is suppressed entirely
            // (still visible via System Jobs → Failed tab).
            var oneHourAgo = now - TimeSpan.FromHours(1);
            var inWindow = new List<(string id, Hangfire.Storage.Monitoring.FailedJobDto job, DateTime failedAt, string signature)>();

            foreach (var (id, job) in failed)
            {
                if (job == null) continue;
                var failedAt = job.FailedAt ?? now;
                if (failedAt < oneHourAgo) continue;

                var methodName = job.Job?.Method?.Name ?? "(unknown)";
                var exceptionType = job.ExceptionType ?? "Unknown";
                var signature = $"{methodName}|{exceptionType}";
                inWindow.Add((id, job, failedAt, signature));
            }

            var signatureCounts = inWindow
                .GroupBy(x => x.signature)
                .ToDictionary(g => g.Key, g => g.Count());

            foreach (var (id, job, failedAt, signature) in inWindow)
            {
                var methodName = job.Job?.Method?.Name ?? "(unknown)";
                var exceptionType = job.ExceptionType ?? "Unknown";
                var exceptionMessage = job.ExceptionMessage ?? "";
                var repetition = signatureCounts[signature];

                IncidentSeverity severity = repetition switch
                {
                    >= 10 => IncidentSeverity.Critical,
                    >= 3 => IncidentSeverity.Warning,
                    _ => IncidentSeverity.Info,
                };

                var description = repetition > 1
                    ? $"{repetition}× in last hour. {TrimLong($"{exceptionType}: {exceptionMessage}", 180)}"
                    : TrimLong($"{exceptionType}: {exceptionMessage}", 200);

                bucket.Add(new IncidentDto
                {
                    Id = $"hangfire:{id}",
                    Type = "hangfire_failed",
                    Severity = severity,
                    Title = $"Hangfire job failed: {methodName}",
                    Description = description,
                    OpenedAt = failedAt,
                    Source = "Hangfire",
                    DetailUrl = "/admin/system-jobs?tab=failed",
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "CollectHangfireFailedJobs failed");
        }
    }

    private async Task CollectStuckRunsAsync(List<IncidentDto> bucket, DateTime now, CancellationToken ct)
    {
        // Heartbeat or start older than 30 min while still Running.
        var threshold = now - TimeSpan.FromMinutes(30);
        var criticalThreshold = now - TimeSpan.FromMinutes(120);

        try
        {
            var stuck = await _db.ScraperRuns
                .AsNoTracking()
                .Where(r => r.Status == ScraperRunStatus.Running
                            && ((r.LastHeartbeat ?? r.StartTime) < threshold))
                .OrderBy(r => r.LastHeartbeat ?? r.StartTime)
                .Take(50)
                .Select(r => new
                {
                    r.Id,
                    r.ScraperConfigurationId,
                    r.StartTime,
                    r.LastHeartbeat,
                    ConfigName = r.ScraperConfiguration.Name
                })
                .ToListAsync(ct);

            foreach (var run in stuck)
            {
                var openedAt = run.LastHeartbeat ?? run.StartTime;
                var severity = openedAt < criticalThreshold
                    ? IncidentSeverity.Critical
                    : IncidentSeverity.Warning;
                bucket.Add(new IncidentDto
                {
                    Id = $"run:{run.Id}",
                    Type = "stuck_scraper_run",
                    Severity = severity,
                    Title = $"Scraper run stuck: {run.ConfigName}",
                    Description = run.LastHeartbeat.HasValue
                        ? $"Last heartbeat {FormatAgo(now - run.LastHeartbeat.Value)}; run still marked Running."
                        : $"Started {FormatAgo(now - run.StartTime)} with no heartbeat; worker may have crashed.",
                    OpenedAt = openedAt,
                    Source = "Scrapers",
                    DetailUrl = $"/admin/scrapers/{run.ScraperConfigurationId}",
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "CollectStuckRunsAsync failed");
        }
    }

    private async Task CollectStuckCancellationsAsync(List<IncidentDto> bucket, DateTime now, CancellationToken ct)
    {
        // A cancellation request that hasn't reached terminal state within
        // 5 minutes. Indicates the worker is unresponsive to the signal.
        var threshold = now - TimeSpan.FromMinutes(5);
        try
        {
            var stuck = await _db.ScraperRuns
                .AsNoTracking()
                .Where(r => r.Status == ScraperRunStatus.Cancelling
                            && (r.LastHeartbeat ?? r.StartTime) < threshold)
                .OrderBy(r => r.LastHeartbeat ?? r.StartTime)
                .Take(25)
                .Select(r => new
                {
                    r.Id,
                    r.ScraperConfigurationId,
                    r.StartTime,
                    r.LastHeartbeat,
                    ConfigName = r.ScraperConfiguration.Name
                })
                .ToListAsync(ct);

            foreach (var run in stuck)
            {
                var openedAt = run.LastHeartbeat ?? run.StartTime;
                bucket.Add(new IncidentDto
                {
                    Id = $"cancel:{run.Id}",
                    Type = "stuck_cancellation",
                    Severity = IncidentSeverity.Critical,
                    Title = $"Cancellation not honored: {run.ConfigName}",
                    Description = $"Run requested Cancelled {FormatAgo(now - openedAt)} but the worker hasn't transitioned to a terminal state.",
                    OpenedAt = openedAt,
                    Source = "Scrapers",
                    DetailUrl = $"/admin/scrapers/{run.ScraperConfigurationId}",
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "CollectStuckCancellationsAsync failed");
        }
    }

    private static HashSet<IncidentSeverity>? ParseSeverityFilter(string? severity)
    {
        if (string.IsNullOrWhiteSpace(severity)) return null;
        var parts = severity.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var set = new HashSet<IncidentSeverity>();
        foreach (var p in parts)
        {
            if (Enum.TryParse<IncidentSeverity>(p, ignoreCase: true, out var s))
            {
                set.Add(s);
            }
        }
        return set.Count > 0 ? set : null;
    }

    private static int SeverityRank(IncidentSeverity s) => s switch
    {
        IncidentSeverity.Critical => 0,
        IncidentSeverity.Warning => 1,
        IncidentSeverity.Info => 2,
        _ => 3,
    };

    private static string TrimLong(string s, int max) =>
        s.Length <= max ? s : s.Substring(0, max - 1) + "…";

    private static string FormatAgo(TimeSpan d)
    {
        if (d.TotalSeconds < 60) return $"{(int)d.TotalSeconds}s ago";
        if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes}m ago";
        if (d.TotalHours < 24) return $"{(int)d.TotalHours}h ago";
        return $"{(int)d.TotalDays}d ago";
    }
}

public enum IncidentSeverity
{
    Info,
    Warning,
    Critical
}

public sealed class IncidentDto
{
    public required string Id { get; init; }
    public required string Type { get; init; }
    public required IncidentSeverity Severity { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    public required DateTime OpenedAt { get; init; }
    public required string Source { get; init; }
    public string? DetailUrl { get; init; }
}

public sealed class IncidentSeverityCountsDto
{
    public int Critical { get; init; }
    public int Warning { get; init; }
    public int Info { get; init; }
}

public sealed class IncidentsResponseDto
{
    public required List<IncidentDto> Incidents { get; init; }
    public required int TotalCount { get; init; }
    public required IncidentSeverityCountsDto Counts { get; init; }
    public required DateTime GeneratedAt { get; init; }
}
