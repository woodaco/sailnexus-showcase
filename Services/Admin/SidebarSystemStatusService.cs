using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin.SystemStatus;
using SailNexus.DTOs.Analytics.SystemMetrics;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Llm.Managed;
using SailNexus.Services.SystemMetrics;

namespace SailNexus.Services.Admin;

/// <inheritdoc />
public sealed class SidebarSystemStatusService : ISidebarSystemStatusService
{
    private const double LlmErrorRateCritical = 0.20;
    private const double LlmErrorRateDegraded = 0.05;
    private const int HangfireFailedCriticalThreshold = 10;
    private const int ScraperErrorsDegradedThreshold = 5;
    private const double BackendCpuDegradedPercent = 80.0;
    private const int LlmWindowMinutes = 5;
    private const int RecentHoursWindow = 1;

    // Scope factory + DI lookup of DbContext-dependent collaborators per
    // parallel branch. The previous design directly injected
    // SailboatNexusContext / IScraperRunRepository / ILlmRequestLogManager /
    // IBoatEnrichmentManager (all scoped, all bound to the SAME
    // SailboatNexusContext instance) and then fanned out five collectors via
    // Task.WhenAll. Three of those branches issued EF queries against the
    // shared context concurrently — EF Core's ConcurrencyDetector tripped
    // every tick with "A second operation was started on this context
    // instance before a previous operation completed." Giving each branch
    // its own scope lets the broadcaster keep its 10s wall budget while
    // staying within EF's threading contract.
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IManagedLlmHealthProbe _managedLlm;
    private readonly ISystemMetricsProvider _metrics;
    private readonly ILogger<SidebarSystemStatusService> _logger;

    public SidebarSystemStatusService(
        IServiceScopeFactory scopeFactory,
        IManagedLlmHealthProbe managedLlm,
        ISystemMetricsProvider metrics,
        ILogger<SidebarSystemStatusService> logger)
    {
        _scopeFactory = scopeFactory;
        _managedLlm = managedLlm;
        _metrics = metrics;
        _logger = logger;
    }

    public async Task<SidebarSystemStatusDto> GetAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        // Each DB-touching collector runs in its own scope so their EF
        // queries can fan out via Task.WhenAll without racing a shared
        // SailboatNexusContext.
        var scrapersTask = SafeAsync(() => CollectScrapersAsync(now, ct), "scrapers");
        var llmTask = SafeAsync(() => CollectLlmAsync(now, ct), "llm");
        var managedTask = SafeAsync(() => CollectManagedLlmAsync(ct), "managed-llm");
        var enrichmentTask = SafeAsync(() => CollectEnrichmentAsync(now, ct), "enrichment");
        var snapshotTask = SafeAsync(() => _metrics.GetSnapshotAsync(ct), "system-metrics");

        await Task.WhenAll(scrapersTask, llmTask, managedTask, enrichmentTask, snapshotTask);

        var scrapers = scrapersTask.Result;
        var llm = llmTask.Result;
        var managed = managedTask.Result;
        var enrichment = enrichmentTask.Result;
        var snapshot = snapshotTask.Result;

        var (resources, unhealthyContainers, criticalContainer) = ProjectResources(snapshot);
        var hangfire = ProjectHangfire(snapshot);

        var (health, reason) = DeriveHealth(
            scrapers, llm, managed, enrichment, hangfire, resources,
            unhealthyContainers, criticalContainer, snapshot);

        return new SidebarSystemStatusDto
        {
            CollectedAtUtc = now,
            Health = health,
            HealthReason = reason,
            Scrapers = scrapers,
            Llm = llm,
            ManagedLlm = managed,
            Enrichment = enrichment,
            Hangfire = hangfire,
            Resources = resources,
        };
    }

    // ---------------- collectors ----------------

    private async Task<ScrapersSection> CollectScrapersAsync(DateTime now, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var runs = scope.ServiceProvider.GetRequiredService<IScraperRunRepository>();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var runningRuns = await runs.GetRunningRunsAsync(ct);
        var enabledTotal = await db.ScraperConfigurations
            .AsNoTracking()
            .CountAsync(c => c.IsActive, ct);
        var cutoff = now.AddHours(-RecentHoursWindow);
        var errors = await db.ScraperRuns
            .AsNoTracking()
            .CountAsync(r => r.EndTime >= cutoff && r.Status == ScraperRunStatus.Failed, ct);
        return new ScrapersSection
        {
            RunningNow = runningRuns.Count,
            EnabledTotal = enabledTotal,
            ErrorsLastHour = errors,
        };
    }

    private async Task<LlmSection> CollectLlmAsync(DateTime now, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var requestLogs = scope.ServiceProvider
            .GetRequiredService<SailNexus.Managers.Abstract.Configuration.Llm.ILlmRequestLogManager>();

        var stats = await requestLogs.GetLlmOverallStatsAsync(
            now.AddMinutes(-LlmWindowMinutes), now, ct);
        return new LlmSection
        {
            Requests5m = (int)Math.Min(stats.TotalRequests, int.MaxValue),
            Errors5m = (int)Math.Min(stats.TotalFailed, int.MaxValue),
            SuccessRate5m = stats.TotalRequests > 0 ? stats.OverallSuccessRate : 1.0,
            AvgDurationMs5m = stats.AvgDurationMs,
        };
    }

    private async Task<ManagedLlmSection> CollectManagedLlmAsync(CancellationToken ct)
    {
        // IManagedLlmHealthProbe.GetHealthSummaryAsync already creates its
        // own scope internally, so no extra scope is needed here.
        var summary = await _managedLlm.GetHealthSummaryAsync(ct);
        return new ManagedLlmSection
        {
            Total = summary.Total,
            Running = summary.Running,
            Healthy = summary.Healthy,
        };
    }

    private async Task<EnrichmentSection> CollectEnrichmentAsync(DateTime now, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var enrichment = scope.ServiceProvider.GetRequiredService<IBoatEnrichmentManager>();

        var stats = await enrichment.GetStatsAsync(now.AddHours(-RecentHoursWindow), now, ct);
        return new EnrichmentSection
        {
            Running = ReadStatus(stats, EnrichmentStatus.Running),
            FailedLastHour = ReadStatus(stats, EnrichmentStatus.Failed),
            DeadLetterCount = stats.DeadLetterCount,
        };
    }

    private static int ReadStatus(EnrichmentStatsDto stats, EnrichmentStatus status) =>
        stats.ByStatus.TryGetValue(status, out var v) ? v : 0;

    // ---------------- projections ----------------

    private static (ResourcesSection? Resources, int UnhealthyContainerCount, string? CriticalContainer) ProjectResources(
        SystemMetricsSnapshot? snapshot)
    {
        if (snapshot is null) return (null, 0, null);

        double stackCpu = 0;
        long stackMem = 0;
        int unhealthy = 0;
        string? criticalContainer = null;

        if (snapshot.Containers is { Available: true } containers)
        {
            foreach (var c in containers.Items)
            {
                // Only count SailNexus-owned services in the resource roll-up.
                // "Other" containers exist on the host but are unrelated.
                if (c.Category == ContainerCategory.Other) continue;

                stackCpu += c.CpuPercent;
                stackMem += (long)c.MemoryBytes;

                var isRunning = string.Equals(c.State, "running", StringComparison.OrdinalIgnoreCase);
                if (!isRunning)
                {
                    unhealthy++;
                    // First container failure surfaces in the health reason
                    // (Application > Infrastructure > ManagedLlm by Category
                    // ordering already applied in SystemMetricsProvider).
                    if (criticalContainer is null &&
                        (string.Equals(c.State, "exited", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(c.State, "dead", StringComparison.OrdinalIgnoreCase)))
                    {
                        criticalContainer = c.Name;
                    }
                }
            }
        }

        var resources = new ResourcesSection
        {
            BackendCpuPercent = snapshot.Process?.ProcessCpuPercent ?? 0,
            BackendMemoryBytes = snapshot.Process?.ProcessMemoryBytes ?? 0,
            StackCpuPercent = Math.Round(stackCpu, 1),
            StackMemoryBytes = stackMem,
            UnhealthyContainerCount = snapshot.Containers?.Available == true ? unhealthy : null,
        };
        return (resources, unhealthy, criticalContainer);
    }

    private static HangfireSection? ProjectHangfire(SystemMetricsSnapshot? snapshot)
    {
        if (snapshot?.Hangfire is null) return null;
        return new HangfireSection
        {
            Enqueued = snapshot.Hangfire.Enqueued,
            Failed = snapshot.Hangfire.Failed,
        };
    }

    // ---------------- health derivation ----------------

    private static (SystemHealthLevel Level, string? Reason) DeriveHealth(
        ScrapersSection? scrapers,
        LlmSection? llm,
        ManagedLlmSection? managed,
        EnrichmentSection? enrichment,
        HangfireSection? hangfire,
        ResourcesSection? resources,
        int unhealthyContainers,
        string? criticalContainer,
        SystemMetricsSnapshot? snapshot)
    {
        // Critical signals — single-source-of-truth, in evaluation order.
        if (criticalContainer is not null)
            return (SystemHealthLevel.Critical, $"container '{criticalContainer}' is not running");
        if (snapshot?.Redis is null && snapshot is not null)
            return (SystemHealthLevel.Critical, "Redis snapshot unavailable");
        if (snapshot?.Sql is null && snapshot is not null)
            return (SystemHealthLevel.Critical, "SQL snapshot unavailable");
        if (llm is not null && llm.Requests5m > 0)
        {
            var errorRate = llm.Requests5m == 0 ? 0 : (double)llm.Errors5m / llm.Requests5m;
            if (errorRate > LlmErrorRateCritical)
                return (SystemHealthLevel.Critical, $"LLM error rate {Pct(errorRate)} in last {LlmWindowMinutes}m");
        }
        if (hangfire is not null && hangfire.Failed > HangfireFailedCriticalThreshold)
            return (SystemHealthLevel.Critical, $"{hangfire.Failed} failed Hangfire jobs");
        if (enrichment is not null && enrichment.DeadLetterCount > 0)
            return (SystemHealthLevel.Critical, $"{enrichment.DeadLetterCount} enrichment job(s) in DLQ");

        // Degraded signals.
        if (unhealthyContainers > 0)
            return (SystemHealthLevel.Degraded, $"{unhealthyContainers} container(s) not running");
        if (llm is not null && llm.Requests5m > 0)
        {
            var errorRate = (double)llm.Errors5m / llm.Requests5m;
            if (errorRate > LlmErrorRateDegraded)
                return (SystemHealthLevel.Degraded, $"LLM error rate {Pct(errorRate)} in last {LlmWindowMinutes}m");
        }
        if (managed is not null && managed.Running > 0 && managed.Healthy < managed.Running)
            return (SystemHealthLevel.Degraded, $"{managed.Running - managed.Healthy} managed LLM instance(s) unhealthy");
        if (scrapers is not null && scrapers.ErrorsLastHour > ScraperErrorsDegradedThreshold)
            return (SystemHealthLevel.Degraded, $"{scrapers.ErrorsLastHour} scraper errors in last hour");
        if (resources is not null && resources.BackendCpuPercent > BackendCpuDegradedPercent)
            return (SystemHealthLevel.Degraded, $"backend CPU at {resources.BackendCpuPercent:F0}%");

        return (SystemHealthLevel.Healthy, null);
    }

    private static string Pct(double v) => $"{v * 100:F0}%";

    // ---------------- safety wrapper ----------------

    private async Task<T?> SafeAsync<T>(Func<Task<T>> factory, string source) where T : class
    {
        try { return await factory(); }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Sidebar system-status source '{Source}' threw; returning null section", source);
            return null;
        }
    }
}
