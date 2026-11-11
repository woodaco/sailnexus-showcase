namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Configuration for the managed LLM runtime — maps from the "ManagedLlm"
/// section of appsettings.json.
/// </summary>
public class ManagedLlmOptions
{
    public const string SectionName = "ManagedLlm";

    /// <summary>
    /// When false, managed-LLM orchestration is disabled: no auto-start,
    /// reaper or reconciler passes, and <c>ManagedLlmLifecycle.StartAsync</c>
    /// refuses to spawn. The Docker engine client stays available so the
    /// generic system containers inventory keeps working.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Unix socket path. Ignored on Windows when DockerNamedPipe is set.</summary>
    public string DockerSocketPath { get; set; } = "/var/run/docker.sock";

    /// <summary>Windows named-pipe URI (e.g., "npipe://./pipe/docker_engine").</summary>
    public string? DockerNamedPipe { get; set; }

    /// <summary>
    /// Filesystem path where GGUF model files live, as seen by the backend
    /// container. ModelFileManager writes + reads GGUFs here.
    /// </summary>
    public string ModelsPathOnBackend { get; set; } = "/var/lib/sailnexus/llm-models";

    /// <summary>
    /// Absolute host path to bind-mount into spawned llama-server containers
    /// so they see the same GGUF files as the backend. When set, the bind
    /// mount takes precedence over <see cref="ModelsVolumeName"/>. When
    /// empty/null, spawned containers use the named volume instead.
    /// Required whenever GGUFs live on a host directory (e.g., repo-local
    /// `dev-data/models`) rather than in a Docker-managed volume.
    /// </summary>
    public string? ModelsHostPath { get; set; }

    /// <summary>Docker volume name mounted into spawned llama-server containers.</summary>
    public string ModelsVolumeName { get; set; } = "llm-models";

    /// <summary>Docker network spawned containers attach to (must reach backend).</summary>
    public string LlmNetworkName { get; set; } = "sailnexus-llm";

    /// <summary>CPU image tag (llama.cpp server).</summary>
    public string CpuImage { get; set; } = "ghcr.io/ggml-org/llama.cpp:server";

    /// <summary>CUDA image tag (llama.cpp server with GPU support).</summary>
    public string CudaImage { get; set; } = "ghcr.io/ggml-org/llama.cpp:server-cuda";

    /// <summary>
    /// Image that ships the ``llama-quantize`` binary. The ``:server`` /
    /// ``:server-cuda`` variants we use for inference only include the
    /// server; the ``:full`` variant bundles every tool (quantize,
    /// convert, etc.). Quantization is CPU-bound — there is no CUDA
    /// variant of this image worth pulling.
    /// </summary>
    public string CpuQuantizerImage { get; set; } = "ghcr.io/ggml-org/llama.cpp:full";

    /// <summary>
    /// Inclusive lower bound of the per-database pool that
    /// <see cref="SailNexus.Models.Configuration.ManagedLlmInstance.HostPort"/> is allocated from. The pool
    /// is unique within ONE stack's database only — two stacks (dev, test,
    /// E2E shards) each hand out 8100 to their first instance — so it is
    /// never published as a host port. See <see cref="PublishHostPort"/>.
    /// </summary>
    public int HostPortRangeStart { get; set; } = 8100;

    /// <summary>Inclusive upper bound of the per-database HostPort pool.</summary>
    public int HostPortRangeEnd { get; set; } = 8199;

    /// <summary>
    /// When true, publish each spawned llama-server's 8080 on
    /// <see cref="HostBindAddress"/> at a Docker-assigned ephemeral host
    /// port (logged at start, visible in <c>docker ps</c>) for operator
    /// debugging with curl / llama-cli. Default <c>false</c>: nothing in
    /// the product reaches a managed instance through a host port — the
    /// readiness probe, reconciler probe, backend and Python router all
    /// dial it by container DNS on <see cref="LlmNetworkName"/>. A fixed
    /// host port per instance would collide across stacks sharing one
    /// Docker daemon, so there is deliberately no fixed-port mode.
    /// </summary>
    public bool PublishHostPort { get; set; }

    /// <summary>How often the reconciler reconciles DB state against Docker reality.</summary>
    public int ReconcilerIntervalSeconds { get; set; } = 30;

    /// <summary>
    /// Prefix for container names — spawned containers are named
    /// "{Prefix}-{StackId}-{InstanceId}-{InstanceName}" (see
    /// <see cref="EffectiveStackId"/>). Must be valid for Docker.
    /// </summary>
    public string ContainerNamePrefix { get; set; } = "sailnexus-llama";

    /// <summary>
    /// Compose-project label written onto every spawned llama-server
    /// container. Defaults to the dev stack project name so spawned
    /// instances group with the rest of the dev compose project in
    /// `docker compose ps` and Docker Desktop / VSCode container views.
    /// E2E sets this to <c>sailnexus-e2e</c> in docker-compose.e2e.yml
    /// so the e2e-spawned managed instances visually group with the
    /// e2e stack instead of polluting the dev project group.
    /// </summary>
    public string ComposeProjectLabel { get; set; } = "sailnexus";

    /// <summary>
    /// Identity of the stack that owns the managed containers this backend
    /// spawns. Several stacks (dev <c>sailnexus</c>, <c>sailnexus-test</c>,
    /// each <c>sailnexus-e2e-N</c> shard) share one Docker daemon and one
    /// <c>sailnexus-llm</c> network, and each has its own database whose
    /// instance ids start at 1. The stack id goes into every container
    /// name (<c>{Prefix}-{StackId}-{InstanceId}-{Name}</c>) and into the
    /// <c>com.sailnexus.stack</c> label, and the reconciler only ever
    /// adopts / prunes containers carrying its own stack id — so two
    /// stacks can never remove or adopt each other's llama-servers.
    /// Blank = <see cref="ComposeProjectLabel"/>, which every compose file
    /// already sets per stack.
    /// </summary>
    public string? StackId { get; set; }

    /// <summary>
    /// The sanitized stack id actually used for names and labels:
    /// <see cref="StackId"/>, else <see cref="ComposeProjectLabel"/>, else
    /// <c>sailnexus</c>.
    /// </summary>
    public string EffectiveStackId
    {
        get
        {
            var raw = !string.IsNullOrWhiteSpace(StackId) ? StackId
                : !string.IsNullOrWhiteSpace(ComposeProjectLabel) ? ComposeProjectLabel
                : "sailnexus";
            var sanitized = ManagedLlmHelpers.SanitizeName(raw!);
            return string.IsNullOrEmpty(sanitized) ? "sailnexus" : sanitized;
        }
    }

    /// <summary>
    /// Master switch for the admin dashboard's container Start / Stop /
    /// Restart buttons. Logs streaming and read-only metrics are
    /// unaffected. Default <c>true</c> for dev / e2e where operators
    /// routinely bounce containers; production deploys that don't want
    /// admins evicting prod services from a browser should set this to
    /// <c>false</c> via <c>MANAGEDLLM__ALLOWCONTAINERACTIONS=false</c>.
    /// The backend enforces this server-side; the dashboard reads the
    /// flag from the snapshot and hides the buttons.
    /// </summary>
    public bool AllowContainerActions { get; set; } = true;

    /// <summary>
    /// Host interface the llama-server container's port is published on.
    /// Defaults to <c>127.0.0.1</c> so managed LLM instances are reachable
    /// ONLY from the local backend process, never from the LAN. Combined
    /// with the per-instance <c>--api-key</c> (see
    /// <see cref="ManagedLlmHelpers.GenerateApiKey"/>) this gives two
    /// layers of isolation: no LAN reachability, and authenticated access
    /// even if loopback is ever exposed by accident.
    ///
    /// Override to <c>0.0.0.0</c> ONLY if you intentionally want the LLM
    /// accessible to other machines on the network (rare — prefer an
    /// authenticated reverse proxy). Doing so leaves the Bearer token as
    /// the only authentication barrier.
    /// </summary>
    public string HostBindAddress { get; set; } = "127.0.0.1";

    /// <summary>
    /// Default per-container resource caps applied when the
    /// <see cref="ManagedLlmInstance"/> row leaves <c>MemoryLimitBytes</c> /
    /// <c>CpuLimit</c> at 0. Without these, a misconfigured GGUF (e.g. a
    /// 70B model on a 32 GB host) can OOM the host. Per-instance overrides
    /// always win — these are pure fallbacks.
    /// </summary>
    public ManagedLlmDefaults Defaults { get; set; } = new();
}

/// <summary>
/// Default resource caps for spawned llama-server containers. Sized for a
/// typical 7-13B Q4 model on a developer workstation; production with
/// larger models should override per-instance.
/// </summary>
public class ManagedLlmDefaults
{
    /// <summary>
    /// Container memory cap in mebibytes. Translated to
    /// <c>HostConfig.Memory</c> (bytes) at spawn. 0 = unlimited (NOT
    /// recommended on shared hosts). Default 8192 MiB = 8 GiB.
    /// </summary>
    public long MemoryLimitMb { get; set; } = 8192;

    /// <summary>
    /// Container CPU cap in fractional cores. Translated to
    /// <c>HostConfig.NanoCPUs</c> (1e9 per core) at spawn. 0 = unlimited.
    /// Default 2.0 cores.
    /// </summary>
    public double CpuLimit { get; set; } = 2.0;

    /// <summary>
    /// How long a Running managed instance can sit without receiving any
    /// LLM request before <see cref="ManagedLlmIdleReaperHostedService"/>
    /// auto-stops it to free resources. The reaper polls every 5 minutes.
    /// Set to 0 to disable idle-reaping entirely. Default 30 minutes.
    /// </summary>
    public int IdleStopMinutes { get; set; } = 30;
}
