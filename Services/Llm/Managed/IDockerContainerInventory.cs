using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Read-only container introspection: list / inspect / stats. Narrow slice
/// of the former IDockerRuntime god-interface (T-0688 wave-0).
/// </summary>
public interface IDockerContainerInventory
{
    Task<ContainerInspectResponse?> InspectAsync(string containerId, CancellationToken ct = default);

    /// <summary>
    /// Every container labelled <c>com.sailnexus.managed=true</c> on this
    /// engine — from EVERY stack sharing the daemon. Callers that act on
    /// the result (the reconciler) must narrow it to their own stack with
    /// <see cref="ManagedLlmHelpers.BelongsToStack(IDictionary{string, string}, ManagedLlmOptions)"/>.
    /// </summary>
    Task<IReadOnlyList<ContainerListResponse>> ListManagedAsync(CancellationToken ct = default);

    /// <summary>
    /// List every container the Docker daemon knows about (running +
    /// stopped). Returns the raw list including unrelated host
    /// containers — most callers want <see cref="ListSailNexusAsync"/>
    /// instead so the panel doesn't surface other Docker projects.
    /// </summary>
    Task<IReadOnlyList<ContainerListResponse>> ListAllAsync(CancellationToken ct = default);

    /// <summary>
    /// List containers that belong to this product: anything in a
    /// <c>sailnexus*</c> compose project (dev / e2e / test stacks) plus
    /// any container labelled <c>com.sailnexus.managed=true</c> (the
    /// dynamically-spawned llama-server siblings, which aren't in any
    /// compose project). Excludes unrelated host containers.
    /// </summary>
    Task<IReadOnlyList<ContainerListResponse>> ListSailNexusAsync(CancellationToken ct = default);

    Task<ContainerStatsResponse?> SampleStatsAsync(string containerId, CancellationToken ct = default);
}
