using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

public interface IManagedLlmBroadcaster
{
    Task InstanceStatusChangedAsync(ManagedLlmInstance instance, string? error = null, CancellationToken ct = default);
    Task InstanceStatsAsync(int instanceId, double cpuPercent, long memBytes, CancellationToken ct = default);
    Task InstanceLogLineAsync(int instanceId, string line, string stream, CancellationToken ct = default);
    Task InstanceDeletedAsync(int instanceId, CancellationToken ct = default);
    Task ModelDownloadProgressAsync(LlmModelFile file, long? bytesPerSec = null, int? etaSeconds = null, CancellationToken ct = default);
    Task ModelDownloadCompletedAsync(LlmModelFile file, CancellationToken ct = default);
    Task ModelDownloadFailedAsync(LlmModelFile file, string error, CancellationToken ct = default);
    Task ModelFileDeletedAsync(int modelFileId, CancellationToken ct = default);

    /// <summary>
    /// Emit a fresh capacity snapshot for <paramref name="engineId"/> to
    /// every admin subscribed to ScraperHub. Fired whenever
    /// <see cref="ManagedGpuAllocation"/> rows change OR the engine's
    /// <c>GpusJson</c> gets refreshed by a probe. Builds its own DB scope
    /// so the caller doesn't need to track a context.
    /// </summary>
    Task EngineCapacityChangedAsync(int engineId, CancellationToken ct = default);

    Task EngineProbeStartedAsync(int engineId, Guid probeId, CancellationToken ct = default);
    Task EngineProbeProgressAsync(int engineId, Guid probeId, string stage, CancellationToken ct = default);
    Task EngineProbeCompletedAsync(int engineId, Guid probeId, bool ok, string? error, int gpuCount, CancellationToken ct = default);
}

/// <summary>
/// Pushes managed-LLM lifecycle events to the admin UI via ScraperHub.
/// Swallows/logs SignalR transport failures so they never block orchestration.
/// </summary>
public class ManagedLlmBroadcaster : IManagedLlmBroadcaster
{
    private readonly IHubContext<ScraperHub> _hub;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ManagedLlmBroadcaster> _logger;

    public ManagedLlmBroadcaster(
        IHubContext<ScraperHub> hub,
        IServiceScopeFactory scopeFactory,
        ILogger<ManagedLlmBroadcaster> logger)
    {
        _hub = hub;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task InstanceStatusChangedAsync(ManagedLlmInstance instance, string? error = null, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ManagedInstanceStatusChanged,
                new
                {
                    id = instance.Id,
                    name = instance.Name,
                    status = instance.Status.ToString(),
                    containerId = instance.ContainerId,
                    hostPort = instance.HostPort,
                    error = error ?? instance.LastError,
                    lastStartedAt = instance.LastStartedAt,
                    lastStoppedAt = instance.LastStoppedAt,
                    restartCount = instance.RestartCount
                },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "InstanceStatusChanged broadcast failed (instance {Id})", instance.Id);
        }
    }

    public async Task InstanceStatsAsync(int instanceId, double cpuPercent, long memBytes, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ManagedInstanceStatsUpdate,
                new { id = instanceId, cpuPercent, memBytes, timestamp = DateTime.UtcNow },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "InstanceStats broadcast failed (instance {Id})", instanceId);
        }
    }

    public async Task InstanceLogLineAsync(int instanceId, string line, string stream, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ManagedInstanceLogLine,
                new { id = instanceId, line, stream, timestamp = DateTime.UtcNow },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "InstanceLogLine broadcast failed (instance {Id})", instanceId);
        }
    }

    public async Task InstanceDeletedAsync(int instanceId, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ManagedInstanceDeleted,
                new { id = instanceId },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "InstanceDeleted broadcast failed (instance {Id})", instanceId);
        }
    }

    public async Task ModelDownloadProgressAsync(LlmModelFile file, long? bytesPerSec = null, int? etaSeconds = null, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ModelDownloadProgress,
                new
                {
                    id = file.Id,
                    displayName = file.DisplayName,
                    percent = file.ProgressPercent,
                    bytesDownloaded = file.BytesDownloaded,
                    totalBytes = file.SizeBytes,
                    bytesPerSec,
                    etaSeconds
                },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelDownloadProgress broadcast failed (file {Id})", file.Id);
        }
    }

    public async Task ModelDownloadCompletedAsync(LlmModelFile file, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ModelDownloadCompleted,
                new { id = file.Id, displayName = file.DisplayName, sizeBytes = file.SizeBytes },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelDownloadCompleted broadcast failed (file {Id})", file.Id);
        }
    }

    public async Task ModelDownloadFailedAsync(LlmModelFile file, string error, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ModelDownloadFailed,
                new { id = file.Id, displayName = file.DisplayName, error },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelDownloadFailed broadcast failed (file {Id})", file.Id);
        }
    }

    public async Task ModelFileDeletedAsync(int modelFileId, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.ModelFileDeleted,
                new { id = modelFileId },
                ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelFileDeleted broadcast failed (file {Id})", modelFileId);
        }
    }

    public async Task EngineCapacityChangedAsync(int engineId, CancellationToken ct = default)
    {
        try
        {
            var snapshot = await BuildCapacitySnapshotAsync(engineId, ct);
            if (snapshot is null) return;
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.EngineCapacityUpdated, snapshot, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "EngineCapacityChanged broadcast failed (engine {Id})", engineId);
        }
    }

    public async Task EngineProbeStartedAsync(int engineId, Guid probeId, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.EngineProbeStarted,
                new { engineId, probeId, startedAt = DateTime.UtcNow }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "EngineProbeStarted broadcast failed (engine {Id})", engineId);
        }
    }

    public async Task EngineProbeProgressAsync(int engineId, Guid probeId, string stage, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.EngineProbeProgress,
                new { engineId, probeId, stage, timestamp = DateTime.UtcNow }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "EngineProbeProgress broadcast failed (engine {Id})", engineId);
        }
    }

    public async Task EngineProbeCompletedAsync(int engineId, Guid probeId, bool ok, string? error, int gpuCount, CancellationToken ct = default)
    {
        try
        {
            await _hub.Clients.All.SendAsync(
                SignalRMethods.Scraper.EngineProbeCompleted,
                new { engineId, probeId, ok, error, gpuCount, completedAt = DateTime.UtcNow }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "EngineProbeCompleted broadcast failed (engine {Id})", engineId);
        }
    }

    /// <summary>
    /// Assemble the same DTO shape <c>DockerEngineController.GetCapacity</c>
    /// returns so the REST and SignalR paths are interchangeable for the UI.
    /// </summary>
    private async Task<object?> BuildCapacitySnapshotAsync(int engineId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var engine = await db.DockerEngines.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == engineId, ct);
        if (engine is null) return null;

        var gpus = GpuInventory.Parse(engine.GpusJson);

        var allocRows = await (from a in db.ManagedGpuAllocations.AsNoTracking()
                               where a.EngineId == engineId
                               join i in db.ManagedLlmInstances.AsNoTracking()
                                   on a.ManagedInstanceId equals i.Id
                               select new
                               {
                                   a.GpuRef,
                                   a.ManagedInstanceId,
                                   InstanceName = i.Name,
                                   a.ReservedMemoryMB,
                                   a.CreatedAt,
                               }).ToListAsync(ct);

        var byRef = allocRows.GroupBy(r => r.GpuRef)
            .ToDictionary(g => g.Key, g => g.ToList());

        var slots = gpus.Select(g =>
        {
            var rows = byRef.TryGetValue(g.Ref, out var rs) ? rs : new();
            var reserved = rows.Sum(r => r.ReservedMemoryMB);
            return new
            {
                @ref = g.Ref,
                name = g.Name,
                totalMemoryMB = g.TotalMemoryMB,
                reservedMemoryMB = reserved,
                freeMemoryMB = Math.Max(0, g.TotalMemoryMB - reserved),
                allocations = rows.Select(r => new
                {
                    managedInstanceId = r.ManagedInstanceId,
                    instanceName = r.InstanceName,
                    reservedMemoryMB = r.ReservedMemoryMB,
                    createdAt = r.CreatedAt,
                }).ToList(),
            };
        }).ToList();

        return new
        {
            engineId,
            gpus = slots,
            sampledAt = DateTime.UtcNow,
        };
    }
}
