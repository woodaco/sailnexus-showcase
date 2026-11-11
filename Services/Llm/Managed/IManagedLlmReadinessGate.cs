using SailNexus.Infrastructure.Boot;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Coordinates startup ordering between <see cref="ManagedLlmAutoStartHostedService"/>
/// (which spawns and readies managed llama-server containers) and downstream
/// services that must NOT probe LlmServer rows until those containers are up —
/// namely <see cref="SailNexus.Services.LlmStartupService"/> (per-server model
/// availability checks) and <see cref="SailNexus.Services.Configuration.ILlmServerRegistrationService"/>
/// (initial route registration).
///
/// The gate completes once AutoStart has finished a single attempt at bringing
/// every ready instance online. A completed task does NOT imply all containers
/// are healthy — it only means "don't wait any longer, it's safe to probe."
///
/// Implementation delegates to <see cref="IBootGate"/> under the
/// <see cref="BootSignals.ManagedLlmAutoStart"/> name so this readiness state
/// is also visible via <c>/api/health/boot</c> and shares its single source
/// of truth with the rest of the boot-coordination layer.
/// </summary>
public interface IManagedLlmReadinessGate
{
    /// <summary>Task that completes when AutoStart has finished its first pass.</summary>
    Task FirstPassCompletedTask { get; }

    /// <summary>Called by AutoStart once it has tried to bring all ready instances online.</summary>
    void SignalFirstPassCompleted();
}

public sealed class ManagedLlmReadinessGate : IManagedLlmReadinessGate
{
    private readonly IBootGate _bootGate;

    public ManagedLlmReadinessGate(IBootGate bootGate)
    {
        _bootGate = bootGate;
    }

    public Task FirstPassCompletedTask =>
        _bootGate.WaitForSignalAsync(BootSignals.ManagedLlmAutoStart, CancellationToken.None);

    public void SignalFirstPassCompleted() => _bootGate.Signal(BootSignals.ManagedLlmAutoStart);
}
