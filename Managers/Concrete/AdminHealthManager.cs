using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Services.Llm.Observability;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Aggregates the five admin-dashboard health pills (scrapers / enrichment /
/// LLM / database / queues). Every probe runs in parallel under a bounded
/// timeout; a slow source returns "unknown" rather than blocking the rest of
/// the response. The endpoint is meant to be polled every few seconds so it
/// must stay fast and cheap.
/// </summary>
public sealed class AdminHealthManager : IAdminHealthManager
{
    /// <summary>
    /// Per-source timeout. Tuned to be aggressively short — the HUD's job is
    /// to render fast, not to wait for a slow probe. A probe that exceeds
    /// this surfaces as state="unknown".
    /// </summary>
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromMilliseconds(750);

    private readonly IScraperCrudManager _scraperCrud;
    private readonly ILlmActivityState _llmActivityState;
    // Use IDbContextFactory so the parallel ProbeScrapersAsync (which fans
    // out through the scoped IScraperCrudManager → SailboatNexusContext) and
    // ProbeDatabaseAsync (Database.CanConnectAsync) don't race a shared
    // scoped context under Task.WhenAll.
    private readonly IDbContextFactory<SailboatNexusContext> _dbContextFactory;
    private readonly ILogger<AdminHealthManager> _logger;

    public AdminHealthManager(
        IScraperCrudManager scraperCrud,
        ILlmActivityState llmActivityState,
        IDbContextFactory<SailboatNexusContext> dbContextFactory,
        ILogger<AdminHealthManager> logger)
    {
        _scraperCrud = scraperCrud ?? throw new ArgumentNullException(nameof(scraperCrud));
        _llmActivityState = llmActivityState ?? throw new ArgumentNullException(nameof(llmActivityState));
        _dbContextFactory = dbContextFactory ?? throw new ArgumentNullException(nameof(dbContextFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<AdminHealthOverviewDto> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        // Fan-out: every probe runs in parallel. Each is wrapped in
        // RunBoundedAsync so it always returns within ProbeTimeout, even if
        // its source service is hanging.
        var scrapers = RunBoundedAsync("scrapers", () => ProbeScrapersAsync(cancellationToken),
            () => Unknown("Scrapers", "/admin/scrapers"));
        var enrichment = RunBoundedAsync("enrichment", () => Task.FromResult(ProbeEnrichment()),
            () => Unknown("Enrichment", "/admin/enrichment"));
        var llm = RunBoundedAsync("llm", () => Task.FromResult(ProbeLlm()),
            () => Unknown("LLM", "/admin/llm/activity"));
        var database = RunBoundedAsync("database", () => ProbeDatabaseAsync(cancellationToken),
            () => Unknown("Database", "/admin/database"));
        var queues = RunBoundedAsync("queues", () => Task.FromResult(ProbeQueues()),
            () => Unknown("Queues", "/admin/system-jobs"));

        await Task.WhenAll(scrapers, enrichment, llm, database, queues).ConfigureAwait(false);

        return new AdminHealthOverviewDto(
            Scrapers: scrapers.Result,
            Enrichment: enrichment.Result,
            Llm: llm.Result,
            Database: database.Result,
            Queues: queues.Result,
            AsOfUtc: DateTime.UtcNow);
    }

    private async Task<AdminHealthPillDto> RunBoundedAsync(
        string label,
        Func<Task<AdminHealthPillDto>> probe,
        Func<AdminHealthPillDto> fallback)
    {
        try
        {
            var task = probe();
            var winner = await Task.WhenAny(task, Task.Delay(ProbeTimeout)).ConfigureAwait(false);
            if (winner != task)
            {
                _logger.LogDebug("Admin health probe '{Label}' exceeded {Timeout}ms", label, ProbeTimeout.TotalMilliseconds);
                return fallback();
            }
            return await task.ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Admin health probe '{Label}' threw", label);
            return fallback();
        }
    }

    private async Task<AdminHealthPillDto> ProbeScrapersAsync(CancellationToken ct)
    {
        var all = await _scraperCrud.GetAllScrapersAsync(ct).ConfigureAwait(false);
        var total = all.Count;
        if (total == 0)
        {
            return new AdminHealthPillDto("unknown", "No scrapers configured", "/admin/scrapers");
        }

        var errorCount = all.Count(s =>
            string.Equals(s.Status.ToString(), "Error", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Status.ToString(), "Failed", StringComparison.OrdinalIgnoreCase));

        if (errorCount == 0)
        {
            return new AdminHealthPillDto("ok", $"{total} scrapers", "/admin/scrapers", Count: 0);
        }
        // > 50% of fleet errored = down; otherwise degraded.
        var state = errorCount * 2 >= total ? "down" : "degraded";
        var word = errorCount == 1 ? "scraper" : "scrapers";
        return new AdminHealthPillDto(state, $"{errorCount} {word} in error", "/admin/scrapers", errorCount);
    }

    private AdminHealthPillDto ProbeEnrichment()
    {
        // Enrichment is always-on; surface the pill so the dashboard layout
        // stays stable and clicking still routes to /admin/enrichment.
        return new AdminHealthPillDto("ok", "Enrichment enabled", "/admin/enrichment");
    }

    private AdminHealthPillDto ProbeLlm()
    {
        var topology = _llmActivityState.GetTopologySnapshot();
        var servers = topology.Servers;
        if (servers.Count == 0)
        {
            // No LLM activity stream yet — backend hasn't observed any
            // requests since boot. Surface as "unknown" rather than "down"
            // because the data plane just hasn't moved.
            return new AdminHealthPillDto("unknown", "No LLM activity observed yet", "/admin/llm/activity");
        }

        var agg = topology.Aggregates;
        // Loud signal first: recent failures > 20% of recent requests → degraded.
        if (agg.FailuresLast60s > 0 && agg.FailuresLast60s * 5 >= Math.Max(1, agg.RequestsLast60s))
        {
            return new AdminHealthPillDto(
                "degraded",
                $"{agg.FailuresLast60s} failures in last 60s",
                "/admin/llm/activity",
                agg.FailuresLast60s);
        }

        if (agg.ActiveRequests > 0)
        {
            return new AdminHealthPillDto(
                "ok",
                $"{agg.ActiveRequests} in-flight · {agg.TokensPerSecond:F0} tok/s",
                "/admin/llm/activity",
                agg.ActiveRequests);
        }
        return new AdminHealthPillDto("ok", $"{servers.Count} servers · idle", "/admin/llm/activity");
    }

    private async Task<AdminHealthPillDto> ProbeDatabaseAsync(CancellationToken ct)
    {
        await using var db = await _dbContextFactory.CreateDbContextAsync(ct).ConfigureAwait(false);
        var reachable = await db.Database.CanConnectAsync(ct).ConfigureAwait(false);
        if (!reachable)
        {
            return new AdminHealthPillDto("down", "Cannot reach database", "/admin/database");
        }
        return new AdminHealthPillDto("ok", "Connected", "/admin/database");
    }

    private AdminHealthPillDto ProbeQueues()
    {
        var storage = JobStorage.Current;
        if (storage is null)
        {
            return new AdminHealthPillDto("unknown", "Hangfire storage not configured", "/admin/system-jobs");
        }
        IMonitoringApi api;
        try
        {
            api = storage.GetMonitoringApi();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Hangfire monitoring API unavailable");
            return new AdminHealthPillDto("unknown", "Hangfire monitoring unavailable", "/admin/system-jobs");
        }

        long failed;
        try
        {
            failed = api.FailedCount();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Hangfire FailedCount() threw");
            return new AdminHealthPillDto("unknown", "Hangfire FailedCount failed", "/admin/system-jobs");
        }

        if (failed == 0)
        {
            return new AdminHealthPillDto("ok", "No failed jobs", "/admin/system-jobs", 0);
        }
        // > 50 failed jobs is a red flag worth showing as down so it stands out.
        var state = failed > 50 ? "down" : "degraded";
        var word = failed == 1 ? "job failed" : "jobs failed";
        return new AdminHealthPillDto(state, $"{failed} {word}", "/admin/system-jobs", (int)Math.Min(failed, int.MaxValue));
    }

    private static AdminHealthPillDto Unknown(string label, string detailUrl) =>
        new AdminHealthPillDto("unknown", $"{label} probe timed out", detailUrl);
}
