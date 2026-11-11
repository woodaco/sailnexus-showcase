using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Allocates GPU slices to managed instances. Holds the canonical view of
/// which GPU has how much free VRAM across currently-running instances.
///
/// Usage pattern: call <see cref="AllocateAsync"/> inside the orchestrator's
/// per-instance lock. On instance stop/delete, call <see cref="FreeAsync"/>.
/// The scheduler writes rows to <see cref="SailboatNexusContext.ManagedGpuAllocations"/>
/// so the Infrastructure UI can render live GPU-capacity bars without
/// re-computing allocations client-side.
/// </summary>
public interface IGpuScheduler
{
    /// <summary>Allocate GPU slices for an instance. Returns the GPU ref(s)
    /// the orchestrator should pass to Docker's DeviceRequests.</summary>
    Task<GpuAllocationResult> AllocateAsync(int instanceId, CancellationToken ct = default);

    /// <summary>Free all allocations for an instance (stop / delete / crash).</summary>
    Task FreeAsync(int instanceId, CancellationToken ct = default);
}

public record GpuAllocationResult(IReadOnlyList<string> GpuRefs, long TotalReservedMemoryMB);

public class GpuScheduler : IGpuScheduler
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly ILogger<GpuScheduler> _logger;

    public GpuScheduler(
        IServiceScopeFactory scopeFactory,
        IManagedLlmBroadcaster broadcaster,
        ILogger<GpuScheduler> logger)
    {
        _scopeFactory = scopeFactory;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public async Task<GpuAllocationResult> AllocateAsync(int instanceId, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var instance = await db.ManagedLlmInstances
            .Include(i => i.LlmModelFile)
            .FirstOrDefaultAsync(i => i.Id == instanceId, ct)
            ?? throw new InvalidOperationException($"Instance {instanceId} not found");

        if (instance.Variant != LlmRuntimeVariant.Cuda)
        {
            // CPU variant — no GPU allocation needed.
            return new GpuAllocationResult(Array.Empty<string>(), 0);
        }

        var engineId = instance.EngineId ?? await db.DockerEngines
            .Where(e => e.IsDefault).Select(e => (int?)e.Id).FirstOrDefaultAsync(ct) ?? 0;
        var engine = engineId > 0
            ? await db.DockerEngines.AsNoTracking().FirstOrDefaultAsync(e => e.Id == engineId, ct)
            : null;
        if (engine is null)
        {
            _logger.LogWarning("No DockerEngine configured for instance {Id}; skipping GPU scheduling", instanceId);
            return new GpuAllocationResult(Array.Empty<string>(), 0);
        }

        var gpus = GpuInventory.Parse(engine.GpusJson);
        if (gpus.Count == 0)
        {
            _logger.LogDebug("Engine {EngineId} has no GPU capacity data; proceeding with unconstrained GPU request", engineId);
            return new GpuAllocationResult(Array.Empty<string>(), 0);
        }

        // Free older allocations for THIS instance first (re-start path) so
        // they don't inflate the "used by others" aggregate.
        var selfExisting = await db.ManagedGpuAllocations
            .Where(a => a.ManagedInstanceId == instanceId).ToListAsync(ct);
        if (selfExisting.Count > 0)
        {
            db.ManagedGpuAllocations.RemoveRange(selfExisting);
            await db.SaveChangesAsync(ct);
        }

        var usedByOthers = await db.ManagedGpuAllocations
            .Where(a => a.EngineId == engineId && a.ManagedInstanceId != instanceId)
            .GroupBy(a => a.GpuRef)
            .Select(g => new { GpuRef = g.Key, Sum = g.Sum(a => a.ReservedMemoryMB) })
            .ToDictionaryAsync(x => x.GpuRef, x => x.Sum, ct);

        var plan = GpuPlanner.Plan(GpuPlanner.FromInstance(instance), gpus, usedByOthers);
        if (!plan.Feasible)
        {
            throw new InvalidOperationException(plan.Reason ?? "GPU placement failed");
        }

        foreach (var slot in plan.Slots)
        {
            db.ManagedGpuAllocations.Add(new ManagedGpuAllocation
            {
                EngineId = engineId,
                GpuRef = slot.GpuRef,
                ManagedInstanceId = instanceId,
                ReservedMemoryMB = slot.ReservedMemoryMB,
            });
        }
        await db.SaveChangesAsync(ct);

        await _broadcaster.EngineCapacityChangedAsync(engineId, ct);

        var totalReserved = 0L;
        var refs = new List<string>(plan.Slots.Count);
        foreach (var s in plan.Slots) { totalReserved += s.ReservedMemoryMB; refs.Add(s.GpuRef); }
        return new GpuAllocationResult(refs, totalReserved);
    }

    public async Task FreeAsync(int instanceId, CancellationToken ct = default)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var rows = await db.ManagedGpuAllocations
            .Where(a => a.ManagedInstanceId == instanceId).ToListAsync(ct);
        if (rows.Count == 0) return;

        var affectedEngines = rows.Select(r => r.EngineId).Distinct().ToList();
        db.ManagedGpuAllocations.RemoveRange(rows);
        await db.SaveChangesAsync(ct);

        foreach (var engineId in affectedEngines)
        {
            await _broadcaster.EngineCapacityChangedAsync(engineId, ct);
        }
    }
}
