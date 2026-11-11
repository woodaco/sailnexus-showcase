using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Constants;

namespace SailNexus.Models.Configuration;

/// <summary>
/// LLM server instance for load-balanced LLM operations. Supports any
/// OpenAI-compatible server (vLLM, LocalAI, Ollama, LM Studio) with
/// health monitoring and automatic failover.
/// </summary>
public class LlmServer
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Full URL including port (e.g., "http://llm.example.internal:1234").</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>Lower numbers are preferred (1 = highest priority).</summary>
    public int Priority { get; set; } = 10;

    /// <summary>Relative weight for weighted round-robin — higher = more requests.</summary>
    public int Weight { get; set; } = 100;

    public int MaxConcurrentRequests { get; set; } = LlmDefaults.MaxConcurrentRequestsPerServer;

    /// <summary>
    /// Optional resource group. Servers sharing a non-null group share a
    /// physical resource (CPU cores / host RAM / a GPU) and must not all be busy
    /// at once — the scraper holds a shared cross-server slot so the group's
    /// COMBINED in-flight requests are capped at <see cref="ResourceGroupMaxConcurrent"/>,
    /// regardless of each member's own <see cref="MaxConcurrentRequests"/>.
    /// Null = ungrouped (the server runs independently). Example: two CPU-bound
    /// llama-servers in group "host-cpu" with cap 1 run strictly one-at-a-time.
    /// </summary>
    public string? ResourceGroup { get; set; }

    /// <summary>
    /// Combined concurrency cap across all servers in <see cref="ResourceGroup"/>.
    /// Defaults to 1 (mutual exclusion) when a group is set but no cap is given.
    /// Ignored when <see cref="ResourceGroup"/> is null.
    /// </summary>
    public int? ResourceGroupMaxConcurrent { get; set; }

    /// <summary>
    /// System-level flag: "is this server currently online and ready to
    /// accept traffic?". Written by the orchestrator (managed instances),
    /// the reconciler, and the health monitor — NEVER by the admin UI
    /// toggle directly. Use <see cref="OperatorEnabled"/> for the admin
    /// toggle semantic.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Admin intent: "should this server receive traffic when healthy?".
    /// Toggled by the UI. When the admin disables a managed server the
    /// container is ALSO stopped; when re-enabled it is restarted.
    /// External (BYO) servers have their routing turned off / on without
    /// any lifecycle side-effect.
    ///
    /// Default true on new rows and on migration backfill — the ambiguity
    /// of pre-migration IsEnabled=false (could be "admin off" or "system
    /// offline") cannot be resolved mechanically and operators only need
    /// one click to re-disable if desired.
    /// </summary>
    public bool OperatorEnabled { get; set; } = true;

    /// <summary>
    /// Computed: the router should route traffic here only when BOTH the
    /// operator has enabled it AND the system considers it online. Not
    /// persisted — derived from <see cref="OperatorEnabled"/>, <see cref="IsEnabled"/>,
    /// and <see cref="HealthStatus"/>.
    /// </summary>
    [NotMapped]
    public bool EffectivelyEnabled =>
        OperatorEnabled
        && IsEnabled
        && HealthStatus != LlmServerHealthStatus.Offline
        && HealthStatus != LlmServerHealthStatus.Unhealthy
        && HealthStatus != LlmServerHealthStatus.Maintenance;

    public LlmServerHealthStatus HealthStatus { get; set; } = LlmServerHealthStatus.Unknown;

    public DateTime? LastHealthCheck { get; set; }

    public double LastResponseTimeMs { get; set; }

    public double LastCpuPercent { get; set; }

    public double LastMemoryPercent { get; set; }

    public double? LastGpuMemoryPercent { get; set; }

    public int ConsecutiveFailures { get; set; }

    public long TotalRequestsProcessed { get; set; }

    public long TotalSuccessfulRequests { get; set; }

    public long TotalFailedRequests { get; set; }

    public double AverageResponseTimeMs { get; set; }

    /// <summary>Comma-separated list of models loaded on this server.</summary>
    public string LoadedModels { get; set; } = string.Empty;

    /// <summary>Comma-separated tags for grouping/filtering (e.g., "fast,gpu,primary").</summary>
    public string Tags { get; set; } = string.Empty;

    public LlmServerType ServerType { get; set; } = LlmServerType.OpenAICompatible;

    public string Notes { get; set; } = string.Empty;

    public bool UseModelWhitelist { get; set; } = false;

    public bool UseModelBlacklist { get; set; } = false;

    /// <summary>
    /// FK to parent provider. Nullable — servers without a provider belong
    /// to the default Local provider.
    /// </summary>
    public int? ProviderId { get; set; }

    /// <summary>
    /// Context window auto-detected from the server (e.g., --ctx-size in llama-server).
    /// Null when not yet detected. This is the REAL limit, not the global config value.
    /// </summary>
    public int? DetectedContextWindow { get; set; }

    /// <summary>How the context window was detected: "server_args", "slots", "ollama_show".</summary>
    public string? ContextWindowSource { get; set; }

    /// <summary>
    /// Per-server request timeout override in seconds. Null = global default.
    /// Server-scoped (hardware/network latency); model-level tuning
    /// (context, sampling, output length) lives on <see cref="LlmServerModelConfig"/>.
    /// </summary>
    public int? TimeoutSecondsOverride { get; set; }

    /// <summary>
    /// Bearer token the router sends in <c>Authorization: Bearer &lt;key&gt;</c>
    /// on every request to this server. Managed llama-server containers
    /// receive this as <c>--api-key</c> at spawn; the router picks it up
    /// from here and authenticates every call.
    ///
    /// Encrypted at rest via <see cref="SailNexus.Data.Encryption.FieldEncryption"/>.
    /// Null for servers that genuinely don't need auth (BYO Ollama on a
    /// trusted LAN, cloud providers that manage keys elsewhere).
    /// </summary>
    public string? ApiKey { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<LlmServerModelConfig> ModelConfigs { get; set; } = new List<LlmServerModelConfig>();

    public virtual LlmProvider? Provider { get; set; }

    /// <summary>
    /// When set, this server row is backed by a managed llama-server container
    /// that the app spawned and supervises. Null for BYO / externally-managed
    /// servers (the fleet gate, other OpenAI-compatible servers on the LAN, etc.).
    /// </summary>
    public virtual ManagedLlmInstance? ManagedInstance { get; set; }

    /// <summary>
    /// Host-health load estimate (0-100, higher = more loaded) from CPU,
    /// memory, and recent response time. Used when the Python router's
    /// health-monitor metrics are missing. Live per-worker queue depth lives
    /// on the router (scraper_service/transport/queued_server_worker.py),
    /// not here.
    /// </summary>
    public double CalculateLoadScore()
    {
        const double cpuWeight = 0.40;
        const double memoryWeight = 0.25;
        const double responseWeight = 0.35;

        var responseScore = Math.Min(100, AverageResponseTimeMs / 50);

        return
            LastCpuPercent * cpuWeight +
            LastMemoryPercent * memoryWeight +
            responseScore * responseWeight;
    }

    public double SuccessRate => TotalRequestsProcessed > 0
        ? (double)TotalSuccessfulRequests / TotalRequestsProcessed * 100
        : 100;
}

public enum LlmServerHealthStatus
{
    Unknown = 0,
    Healthy = 1,
    Degraded = 2,
    Unhealthy = 3,
    Offline = 4,
    Maintenance = 5
}

public enum LlmServerType
{
    /// <summary>Standard OpenAI-compatible API (LM Studio, vLLM, LocalAI, etc.).</summary>
    OpenAICompatible = 0,

    /// <summary>Ollama server — uses options dict with num_ctx, num_predict, etc.</summary>
    Ollama = 1,

    /// <summary>Explicit LM Studio (same API as OpenAICompatible).</summary>
    LMStudio = 2,

    /// <summary>vLLM inference server — OpenAI-compatible wire protocol, distinct enum so the router can apply vLLM-specific options.</summary>
    VLLM = 3,

    /// <summary>
    /// Bare llama.cpp <c>llama-server</c> binary — exposes an OpenAI-compatible
    /// chat/completions API plus a <c>/health</c> liveness endpoint that returns
    /// 200 once the model is loaded. Same wire protocol as
    /// <see cref="OpenAICompatible"/>; the distinct enum value lets the health
    /// monitor pick the right probe path (<c>/health</c> rather than
    /// <c>/v1/models</c>).
    /// </summary>
    LlamaCpp = 4
}
