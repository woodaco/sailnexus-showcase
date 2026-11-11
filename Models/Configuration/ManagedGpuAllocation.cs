namespace SailNexus.Models.Configuration;

/// <summary>
/// One row per (engine, GPU, instance) reservation. Written by the
/// orchestrator's scheduler inside the StartAsync transaction. Freed on
/// StopAsync/DeleteAsync/Crashed. Lets admins see current GPU allocation
/// at a glance and prevents the scheduler from over-committing VRAM.
/// </summary>
public class ManagedGpuAllocation
{
    public int Id { get; set; }

    public int EngineId { get; set; }

    /// <summary>Integer GPU index as a string ("0", "1") or MIG UUID ("MIG-abc…").</summary>
    public string GpuRef { get; set; } = string.Empty;

    public int ManagedInstanceId { get; set; }

    /// <summary>
    /// Estimated VRAM this instance reserves on this GPU slice. When the
    /// instance spans multiple GPUs via tensor-split this reflects that
    /// GPU's portion of the total estimate.
    /// </summary>
    public long ReservedMemoryMB { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual DockerEngine? Engine { get; set; }
    public virtual ManagedLlmInstance? ManagedInstance { get; set; }
}
