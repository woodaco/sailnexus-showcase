using Docker.DotNet;
using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class DockerContainerInventory : IDockerContainerInventory
{
    private readonly DockerEngineClient _client;
    private readonly ILogger<DockerContainerInventory> _logger;

    public DockerContainerInventory(DockerEngineClient client, ILogger<DockerContainerInventory> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<ContainerInspectResponse?> InspectAsync(string containerId, CancellationToken ct = default)
    {
        try
        {
            return await _client.Require().Containers.InspectContainerAsync(containerId, ct);
        }
        catch (DockerContainerNotFoundException)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ContainerListResponse>> ListManagedAsync(CancellationToken ct = default)
    {
        var client = _client.Require();
        var list = await client.Containers.ListContainersAsync(
            new ContainersListParameters
            {
                All = true,
                Filters = new Dictionary<string, IDictionary<string, bool>>
                {
                    ["label"] = new Dictionary<string, bool> { [$"{DockerEngineClient.ManagedLabel}=true"] = true }
                }
            },
            ct);
        return list.ToList();
    }

    public async Task<IReadOnlyList<ContainerListResponse>> ListAllAsync(CancellationToken ct = default)
    {
        var client = _client.Require();
        var list = await client.Containers.ListContainersAsync(
            new ContainersListParameters { All = true },
            ct);
        return list.ToList();
    }

    public async Task<IReadOnlyList<ContainerListResponse>> ListSailNexusAsync(CancellationToken ct = default)
    {
        // Self-discovery: every backend instance scopes its dashboard to
        // its own compose project (ManagedLlm:ComposeProjectLabel).
        //   • dev backend (project "sailnexus") sees sailnexus_*
        //   • e2e backend (project "sailnexus-e2e") sees sailnexus-e2e_*
        //   • prod backend (operator sets it to "sailnexus-prod") sees
        //     prod containers only
        // Filtering happens client-side: Docker's label filter ANDs
        // values for the same key, and we want OR across (project,
        // managed-label, name-prefix).
        var all = await ListAllAsync(ct);
        var options = _client.Options;
        var prefix = $"{options.ContainerNamePrefix ?? "sailnexus-llama"}-{options.EffectiveStackId}-";
        return all.Where(c => IsInScope(c, options.ComposeProjectLabel, prefix, options.EffectiveStackId)).ToList();
    }

    /// <summary>
    /// Dashboard scope: this stack's compose project, plus managed
    /// containers that belong to THIS stack (label or stack-scoped name
    /// prefix). Other stacks' managed siblings are out of scope even though
    /// they carry the same managed label.
    /// </summary>
    internal static bool IsInScope(
        ContainerListResponse c, string projectLabel, string managedNamePrefix, string stackId)
    {
        if (c.Labels is not null)
        {
            if (!string.IsNullOrEmpty(projectLabel)
                && c.Labels.TryGetValue("com.docker.compose.project", out var project)
                && string.Equals(project, projectLabel, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
            if (c.Labels.TryGetValue(DockerEngineClient.ManagedLabel, out var managed)
                && string.Equals(managed, "true", StringComparison.OrdinalIgnoreCase)
                && ManagedLlmHelpers.BelongsToStack(c.Labels, stackId, projectLabel))
            {
                return true;
            }
        }
        var name = c.Names?.FirstOrDefault()?.TrimStart('/');
        return !string.IsNullOrEmpty(name)
               && !string.IsNullOrEmpty(managedNamePrefix)
               && name.StartsWith(managedNamePrefix, StringComparison.OrdinalIgnoreCase);
    }

    public async Task<ContainerStatsResponse?> SampleStatsAsync(string containerId, CancellationToken ct = default)
    {
        ContainerStatsResponse? last = null;
        var tcs = new TaskCompletionSource<ContainerStatsResponse?>();

        var progress = new Progress<ContainerStatsResponse>(stat =>
        {
            last = stat;
            tcs.TrySetResult(stat);
        });

        try
        {
            await _client.Require().Containers.GetContainerStatsAsync(
                containerId,
                new ContainerStatsParameters { Stream = false, OneShot = true },
                progress,
                ct);
        }
        catch (DockerContainerNotFoundException)
        {
            return null;
        }
        return last;
    }
}
