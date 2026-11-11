using System.Data;
using System.Diagnostics;
using System.Globalization;
using Hangfire;
using Hangfire.Storage;
using Hangfire.Storage.Monitoring;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.DTOs.Analytics.SystemMetrics;
using SailNexus.Services.Llm.Managed;
using StackExchange.Redis;

namespace SailNexus.Services.SystemMetrics;

/// <summary>
/// Real multi-source metrics collector. Each section is wrapped in its own
/// try/catch so one dead source (Docker socket unmounted, Redis off, SQL DMV
/// permission denied) never crashes the whole snapshot.
/// </summary>
public class SystemMetricsProvider : ISystemMetricsProvider
{
    private const int ContainerIdShortLength = 12;
    private const int RecentFailuresLimit = 5;
    private const double PercentMultiplier = 100.0;
    private const int PercentDecimalPlaces = 2;
    private const double MaxProcessCpuPercent = 100;
    private const string SqlInstanceName = "SailboatNexus";
    private const string SqlMetricsQuery = @"
SELECT
  (SELECT COUNT(*) FROM sys.dm_exec_connections) AS ConnectionCount,
  (SELECT COUNT(*) FROM sys.dm_exec_sessions WHERE is_user_process = 1) AS SessionCount,
  ISNULL((SELECT TOP 1 cntr_value FROM sys.dm_os_performance_counters
           WHERE counter_name = 'Transactions/sec' AND instance_name = '" + SqlInstanceName + @"'), 0) AS Tps,
  ISNULL((SELECT SUM(total_logical_reads) FROM sys.dm_exec_query_stats), 0) AS TotalLogicalReads;";

    private readonly IDockerSetup _dockerSetup;
    private readonly IDockerContainerInventory _dockerInventory;
    private readonly IConnectionMultiplexer? _redis;
    private readonly SailboatNexusContext _db;
    private readonly ILogger<SystemMetricsProvider> _logger;
    private readonly ManagedLlmOptions _managedLlmOptions;

    public SystemMetricsProvider(
        IDockerSetup dockerSetup,
        IDockerContainerInventory dockerInventory,
        SailboatNexusContext db,
        ILogger<SystemMetricsProvider> logger,
        IOptions<ManagedLlmOptions> managedLlmOptions,
        IConnectionMultiplexer? redis = null)
    {
        _dockerSetup = dockerSetup;
        _dockerInventory = dockerInventory;
        _db = db;
        _logger = logger;
        _managedLlmOptions = managedLlmOptions.Value;
        _redis = redis;
    }

    public async Task<SystemMetricsSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var snapshot = new SystemMetricsSnapshot
        {
            CollectedAt = DateTime.UtcNow,
            Process = CollectProcess(),
        };

        snapshot.Containers = await CollectContainersAsync(ct);
        snapshot.Hangfire = CollectHangfire();
        snapshot.Redis = CollectRedis();
        snapshot.Sql = await CollectSqlAsync(ct);

        return snapshot;
    }

    // ---------------- Docker ----------------

    private async Task<ContainerMetrics> CollectContainersAsync(CancellationToken ct)
    {
        var result = new ContainerMetrics
        {
            Available = false,
            Scope = _managedLlmOptions.ComposeProjectLabel,
            ActionsEnabled = _managedLlmOptions.AllowContainerActions,
        };
        try
        {
            if (!await _dockerSetup.IsAvailableAsync(ct))
            {
                return result;
            }

            // Filter to our compose stacks + managed-LLM siblings — the
            // backend has the host docker.sock mounted, so listing all
            // containers would surface unrelated host projects in the
            // admin panel.
            var containers = await _dockerInventory.ListSailNexusAsync(ct);
            var hostMemory = await _dockerSetup.GetHostMemoryBytesAsync(ct);
            var selfHostname = Environment.MachineName;
            result.Available = true;

            foreach (var c in containers)
            {
                try
                {
                    var name = c.Names?.FirstOrDefault()?.TrimStart('/')
                               ?? c.ID[..Math.Min(ContainerIdShortLength, c.ID.Length)];
                    var (project, service) = ReadComposeLabels(c);
                    var metric = new ContainerMetric
                    {
                        Name = name,
                        State = c.State ?? "unknown",
                        ComposeProject = project,
                        ComposeService = service,
                        Category = ClassifyCategory(name, service),
                        // The Docker container ID prefix becomes the
                        // hostname inside that container — match against
                        // backend's MachineName to flag the self entry so
                        // the UI can hide self-destructive Stop/Restart.
                        IsSelf = !string.IsNullOrEmpty(selfHostname)
                                 && c.ID.StartsWith(selfHostname, StringComparison.OrdinalIgnoreCase),
                    };

                    if (string.Equals(c.State, "running", StringComparison.OrdinalIgnoreCase))
                    {
                        var stats = await _dockerInventory.SampleStatsAsync(c.ID, ct);
                        if (stats is not null)
                        {
                            metric.CpuPercent = CalculateCpuPercent(stats);
                            metric.MemoryBytes = stats.MemoryStats?.Usage ?? 0UL;
                            var rawLimit = stats.MemoryStats?.Limit ?? 0UL;
                            var explicitLimit = ResolveExplicitMemoryLimit(rawLimit, hostMemory);
                            metric.MemoryLimitBytes = explicitLimit;
                            metric.MemoryPercent = explicitLimit is > 0
                                ? Math.Round((double)metric.MemoryBytes / explicitLimit.Value * PercentMultiplier, PercentDecimalPlaces)
                                : 0;
                            if (stats.Networks is not null)
                            {
                                ulong rx = 0, tx = 0;
                                foreach (var kv in stats.Networks)
                                {
                                    rx += kv.Value.RxBytes;
                                    tx += kv.Value.TxBytes;
                                }
                                metric.NetworkRxBytes = rx;
                                metric.NetworkTxBytes = tx;
                            }
                        }
                    }

                    result.Items.Add(metric);
                }
                catch (Exception inner)
                {
                    _logger.LogDebug(inner, "Failed to sample stats for container {Id}", c.ID);
                }
            }

            // Stable, deterministic ordering: app services first
            // (backend/frontend/python-scraper), then infra
            // (sqlserver/redis/qdrant/flaresolverr), then managed LLMs,
            // then anything else. Within each group, alphabetical by name.
            result.Items = result.Items
                .OrderBy(m => (int)m.Category)
                .ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Docker container metrics unavailable");
            result.Available = false;
        }
        return result;
    }

    private static (string? project, string? service) ReadComposeLabels(
        Docker.DotNet.Models.ContainerListResponse c)
    {
        if (c.Labels is null) return (null, null);
        c.Labels.TryGetValue("com.docker.compose.project", out var project);
        c.Labels.TryGetValue("com.docker.compose.service", out var service);
        return (string.IsNullOrEmpty(project) ? null : project,
                string.IsNullOrEmpty(service) ? null : service);
    }

    private static ContainerCategory ClassifyCategory(string name, string? service)
    {
        // Match on compose service name (stable across project prefixes)
        // first, then fall back to container name (which carries the
        // sailnexus-llama- prefix for managed instances).
        var key = service ?? name;
        return key switch
        {
            "backend" or "frontend" or "python-scraper" => ContainerCategory.Application,
            "sqlserver" or "redis" or "qdrant" or "flaresolverr" => ContainerCategory.Infrastructure,
            _ when name.StartsWith("sailnexus-llama-", StringComparison.OrdinalIgnoreCase)
                => ContainerCategory.ManagedLlm,
            _ => ContainerCategory.Other,
        };
    }

    private static ulong? ResolveExplicitMemoryLimit(ulong rawLimit, ulong hostMemory)
    {
        // Docker reports memory_stats.limit = host RAM when the container
        // has no cgroup memory cap. Treat anything within 5% of the host
        // total as "no explicit limit" so the UI can hide the bogus
        // 99.9% memory bar that would otherwise appear for sqlserver,
        // redis, etc.
        if (rawLimit == 0) return null;
        if (hostMemory > 0 && rawLimit >= (ulong)(hostMemory * 0.95)) return null;
        return rawLimit;
    }

    private static double CalculateCpuPercent(Docker.DotNet.Models.ContainerStatsResponse stats)
    {
        // Standard Docker CPU % formula:
        // delta_cpu / delta_system * online_cpus * 100
        var cpuDelta = (double)(stats.CPUStats?.CPUUsage?.TotalUsage ?? 0UL)
                     - (double)(stats.PreCPUStats?.CPUUsage?.TotalUsage ?? 0UL);
        var systemDelta = (double)(stats.CPUStats?.SystemUsage ?? 0UL)
                        - (double)(stats.PreCPUStats?.SystemUsage ?? 0UL);
        var onlineCpus = stats.CPUStats?.OnlineCPUs ?? 0U;
        if (onlineCpus == 0 && stats.CPUStats?.CPUUsage?.PercpuUsage is { Count: > 0 } percpu)
        {
            onlineCpus = (uint)percpu.Count;
        }
        if (cpuDelta > 0 && systemDelta > 0 && onlineCpus > 0)
        {
            return Math.Round(cpuDelta / systemDelta * onlineCpus * PercentMultiplier, PercentDecimalPlaces);
        }
        return 0;
    }

    // ---------------- Hangfire ----------------

    private HangfireMetrics? CollectHangfire()
    {
        try
        {
            var storage = JobStorage.Current;
            if (storage is null) return null;
            var api = storage.GetMonitoringApi();
            var stats = api.GetStatistics();

            var failedPage = SafeFailedJobs(api);
            var recent = failedPage
                .Take(RecentFailuresLimit)
                .Select(kv => new FailedJobSummary
                {
                    JobId = kv.Key,
                    Method = kv.Value?.Job is null
                        ? "<unknown>"
                        : $"{kv.Value.Job.Type?.Name}.{kv.Value.Job.Method?.Name}",
                    FailedAt = kv.Value?.FailedAt,
                    ExceptionType = kv.Value?.ExceptionType,
                    ExceptionMessage = kv.Value?.ExceptionMessage,
                })
                .ToList();

            long enqueued = 0;
            try
            {
                // Sum enqueued across all queues — 'default' is our primary
                // but jobs may be routed elsewhere.
                foreach (var q in api.Queues())
                {
                    enqueued += q.Length;
                }
            }
            catch
            {
                enqueued = stats.Enqueued;
            }

            return new HangfireMetrics
            {
                Enqueued = enqueued,
                Scheduled = stats.Scheduled,
                Processing = stats.Processing,
                Succeeded = stats.Succeeded,
                Failed = stats.Failed,
                RecentFailures = recent,
            };
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Hangfire metrics unavailable");
            return null;
        }
    }

    private JobList<FailedJobDto> SafeFailedJobs(IMonitoringApi api)
    {
        try { return api.FailedJobs(0, RecentFailuresLimit); }
        catch (Exception ex) { _logger.LogWarning(ex, "Failed to retrieve Hangfire failed jobs"); return new JobList<FailedJobDto>(Enumerable.Empty<KeyValuePair<string, FailedJobDto>>()); }
    }

    // ---------------- Redis ----------------

    private RedisMetrics? CollectRedis()
    {
        try
        {
            if (_redis is null || !_redis.IsConnected) return null;
            var endpoint = _redis.GetEndPoints().FirstOrDefault();
            if (endpoint is null) return null;
            var server = _redis.GetServer(endpoint);
            var groups = server.Info();

            var kv = groups.SelectMany(g => g).ToDictionary(k => k.Key, v => v.Value, StringComparer.OrdinalIgnoreCase);

            return new RedisMetrics
            {
                UsedMemoryBytes = ParseLong(kv, "used_memory"),
                ConnectedClients = (int)ParseLong(kv, "connected_clients"),
                UptimeSeconds = ParseLong(kv, "uptime_in_seconds"),
            };
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Redis metrics unavailable");
            return null;
        }
    }

    private static long ParseLong(IDictionary<string, string> kv, string key)
    {
        return kv.TryGetValue(key, out var v)
               && long.TryParse(v, NumberStyles.Any, CultureInfo.InvariantCulture, out var n)
            ? n
            : 0;
    }

    // ---------------- SQL ----------------

    private async Task<SqlMetrics?> CollectSqlAsync(CancellationToken ct)
    {
        try
        {
            var conn = _db.Database.GetDbConnection();
            var wasClosed = conn.State != ConnectionState.Open;
            if (wasClosed) await conn.OpenAsync(ct);

            try
            {
                using var cmd = conn.CreateCommand();
                cmd.CommandText = SqlMetricsQuery;
                using var reader = await cmd.ExecuteReaderAsync(ct);
                if (!await reader.ReadAsync(ct)) return null;
                return new SqlMetrics
                {
                    ConnectionCount = SafeInt(reader, 0),
                    SessionCount = SafeInt(reader, 1),
                    TransactionsPerSecond = SafeLong(reader, 2),
                    TotalLogicalReads = SafeLong(reader, 3),
                };
            }
            finally
            {
                if (wasClosed) await conn.CloseAsync();
            }
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "SQL DMV metrics unavailable");
            return null;
        }
    }

    private static int SafeInt(System.Data.Common.DbDataReader r, int i) =>
        r.IsDBNull(i) ? 0 : Convert.ToInt32(r.GetValue(i), CultureInfo.InvariantCulture);

    private static long SafeLong(System.Data.Common.DbDataReader r, int i) =>
        r.IsDBNull(i) ? 0 : Convert.ToInt64(r.GetValue(i), CultureInfo.InvariantCulture);

    // ---------------- Process ----------------

    private static ProcessMetrics CollectProcess()
    {
        try
        {
            var p = Process.GetCurrentProcess();
            var uptime = DateTime.UtcNow - p.StartTime.ToUniversalTime();
            var cpuSeconds = p.TotalProcessorTime.TotalSeconds;
            var cpuPercent = uptime.TotalSeconds > 0
                ? Math.Round(cpuSeconds / uptime.TotalSeconds * PercentMultiplier / Math.Max(1, Environment.ProcessorCount), PercentDecimalPlaces)
                : 0;
            return new ProcessMetrics
            {
                ProcessCpuPercent = Math.Min(cpuPercent, MaxProcessCpuPercent),
                ProcessMemoryBytes = p.WorkingSet64,
                GcHeapBytes = GC.GetTotalMemory(forceFullCollection: false),
                ThreadCount = p.Threads.Count,
                UptimeSeconds = uptime.TotalSeconds,
            };
        }
        catch
        {
            return new ProcessMetrics();
        }
    }
}
