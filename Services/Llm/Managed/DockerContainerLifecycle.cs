using Docker.DotNet;
using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class DockerContainerLifecycle : IDockerContainerLifecycle
{
    private readonly DockerEngineClient _client;
    private readonly ILogger<DockerContainerLifecycle> _logger;

    public DockerContainerLifecycle(DockerEngineClient client, ILogger<DockerContainerLifecycle> logger)
    {
        _client = client;
        _logger = logger;
    }

    public async Task<string> CreateContainerAsync(ContainerSpec spec, CancellationToken ct = default)
    {
        var client = _client.Require();

        // Idempotent create: a container with this exact name may already
        // exist (prior backend session with RestartPolicy=UnlessStopped,
        // racing GPU prober, manual docker debug). Force-remove it so the
        // Create call never hits a 409 Conflict. Docker accepts the name as
        // the id argument. 404s are expected and ignored.
        try
        {
            await client.Containers.RemoveContainerAsync(
                spec.Name,
                new ContainerRemoveParameters { Force = true, RemoveVolumes = false },
                ct);
            _logger.LogInformation("Removed pre-existing container {Name} before re-create", spec.Name);
        }
        catch (DockerContainerNotFoundException) { }
        catch (DockerApiException apiExc) when ((int)apiExc.StatusCode == 404) { }

        // Bind-mount the app's own models folder when native dev gives us a
        // host path; otherwise use the Docker named volume (backend-in-docker
        // mode, where both backend + llama-server share the same volume).
        var modelsMount = !string.IsNullOrWhiteSpace(spec.ModelsHostPath)
            ? new Mount { Type = "bind", Source = spec.ModelsHostPath, Target = "/models", ReadOnly = true }
            : new Mount { Type = "volume", Source = spec.ModelsVolumeName, Target = "/models", ReadOnly = true };

        // Host-port publish is opt-in (ManagedLlm:PublishHostPort) and only
        // for operator debugging (curl, llama-cli). Backend + Python router
        // and every readiness / reconciler probe reach the container via
        // sailnexus-llm container DNS; the host port is never on the
        // probe/routing path. When published it is a Docker-assigned
        // ephemeral port (HostPort ""), so stacks sharing this daemon can
        // never fight over it, and it binds 127.0.0.1 unless an operator
        // explicitly flips HostBindAddress — at which point the
        // per-instance --api-key is the only remaining auth barrier.
        Dictionary<string, IList<PortBinding>>? portBindings = null;
        if (spec.HostPort is int hostPort)
        {
            portBindings = new Dictionary<string, IList<PortBinding>>
            {
                ["8080/tcp"] = new List<PortBinding>
                {
                    new PortBinding
                    {
                        HostIP = string.IsNullOrWhiteSpace(_client.Options.HostBindAddress)
                            ? "127.0.0.1"
                            : _client.Options.HostBindAddress,
                        HostPort = hostPort > 0 ? hostPort.ToString() : string.Empty
                    }
                }
            };
        }

        var hostConfig = new HostConfig
        {
            NetworkMode = spec.NetworkName,
            PortBindings = portBindings,
            Mounts = new List<Mount> { modelsMount },
            // RestartPolicy=No so managed containers never outlive the
            // backend session. If backend stops (dev.sh stop, host reboot,
            // Docker daemon restart), the llama-server container stays down
            // — no GPU / RAM consumed when nobody's developing. In-session
            // crashes are handled by ManagedLlmReconcilerHostedService's
            // bounded-backoff auto-recovery, which runs through the code
            // path the orchestrator already owns.
            RestartPolicy = new RestartPolicy { Name = RestartPolicyKind.No },
            Memory = spec.MemoryLimitBytes > 0 ? spec.MemoryLimitBytes : 0,

            // Container hardening: llama-server needs network + read access to
            // /models and write access to /tmp — nothing else. Drop all Linux
            // capabilities, disable privilege escalation, mount the rootfs
            // read-only, give it a tmpfs at /tmp for runtime state, cap PID
            // count so a runaway process can't fork-bomb the host.
            CapDrop = new List<string> { "ALL" },
            CapAdd = new List<string>(),
            SecurityOpt = new List<string> { "no-new-privileges:true" },
            ReadonlyRootfs = true,
            Tmpfs = new Dictionary<string, string>
            {
                ["/tmp"] = "rw,size=256m",
            },
            PidsLimit = 512,
        };

        if (spec.CpuLimit > 0)
        {
            hostConfig.NanoCPUs = (long)(spec.CpuLimit * 1_000_000_000L);
        }

        if (spec.RequestGpu)
        {
            // Explicit GpuRefs (from IGpuScheduler) take precedence — multi-GPU
            // tensor-split and MIG UUIDs all flow through this path. Fall back
            // to GpuIndex (single-GPU pin) for backward compat, and finally
            // to Count=-1 ("all GPUs") when neither is set.
            List<string>? deviceIds = null;
            int count = -1;
            if (spec.GpuRefs is { Count: > 0 })
            {
                deviceIds = spec.GpuRefs.ToList();
                count = 0; // Docker API: DeviceIDs populated → Count must be 0
            }
            else if (spec.GpuIndex.HasValue)
            {
                deviceIds = new List<string> { spec.GpuIndex.Value.ToString() };
                count = 0;
            }

            hostConfig.DeviceRequests = new List<DeviceRequest>
            {
                new DeviceRequest
                {
                    Driver = "nvidia",
                    Count = count,
                    DeviceIDs = deviceIds,
                    Capabilities = new List<IList<string>> { new List<string> { "gpu", "compute", "utility" } }
                }
            };
        }

        var parameters = new CreateContainerParameters
        {
            Name = spec.Name,
            Image = spec.Image,
            Entrypoint = spec.Entrypoint,
            Cmd = spec.Args,
            ExposedPorts = new Dictionary<string, EmptyStruct> { ["8080/tcp"] = default },
            HostConfig = hostConfig,
            Labels = spec.Labels.ToDictionary(kv => kv.Key, kv => kv.Value)
        };

        var response = await client.Containers.CreateContainerAsync(parameters, ct);
        _logger.LogInformation("Created managed container {Name} → {Id}", spec.Name, response.ID[..12]);

        foreach (var warning in response.Warnings ?? [])
        {
            _logger.LogWarning("Docker warning creating {Name}: {Warning}", spec.Name, warning);
        }

        return response.ID;
    }

    public async Task StartAsync(string containerId, CancellationToken ct = default)
    {
        await _client.Require().Containers.StartContainerAsync(containerId, new ContainerStartParameters(), ct);
    }

    public async Task StopAsync(string containerId, int timeoutSeconds = 15, CancellationToken ct = default)
    {
        await _client.Require().Containers.StopContainerAsync(
            containerId,
            new ContainerStopParameters { WaitBeforeKillSeconds = (uint)Math.Max(0, timeoutSeconds) },
            ct);
    }

    public async Task RestartAsync(string containerId, int timeoutSeconds = 15, CancellationToken ct = default)
    {
        await _client.Require().Containers.RestartContainerAsync(
            containerId,
            new ContainerRestartParameters { WaitBeforeKillSeconds = (uint)Math.Max(0, timeoutSeconds) },
            ct);
    }

    public async Task RemoveAsync(string containerId, bool force = false, CancellationToken ct = default)
    {
        await _client.Require().Containers.RemoveContainerAsync(
            containerId,
            new ContainerRemoveParameters { Force = force, RemoveVolumes = false },
            ct);
    }
}
