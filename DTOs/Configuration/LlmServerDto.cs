using SailNexus.Constants;
using SailNexus.Models.Configuration;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO representing an LLM server instance for load-balanced LLM operations.
/// Supports any OpenAI-compatible server (vLLM, LocalAI, etc.)
/// </summary>
public class LlmServerDto
{
    public int Id { get; set; }

    /// <summary>
    /// Human-readable name for the server (e.g., "GPU Workstation 1")
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Full URL including port (e.g., "http://llm.example.internal:1234")
    /// </summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Server priority (1 = highest priority, used for failover ordering)
    /// </summary>
    public int Priority { get; set; } = 10;

    /// <summary>
    /// Relative weight for weighted round-robin (higher = more requests)
    /// </summary>
    public int Weight { get; set; } = 100;

    /// <summary>
    /// Maximum concurrent requests this server can handle
    /// </summary>
    public int MaxConcurrentRequests { get; set; } = LlmDefaults.MaxConcurrentRequestsPerServer;

    /// <summary>
    /// System-level flag: is the server considered online by the orchestrator /
    /// reconciler / health monitor right now? NOT written by the admin UI
    /// toggle; the toggle writes <see cref="OperatorEnabled"/>.
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Admin intent: should this server receive traffic when healthy? The
    /// Local Servers toggle binds to this field. For managed servers,
    /// disabling also stops the container; enabling restarts it.
    /// </summary>
    public bool OperatorEnabled { get; set; } = true;

    /// <summary>
    /// Current health status as string (e.g., "Healthy", "Unhealthy", "Maintenance", "Degraded", "Offline", "Unknown")
    /// </summary>
    public string HealthStatus { get; set; } = "Unknown";

    /// <summary>
    /// Timestamp of last health check
    /// </summary>
    public DateTime? LastHealthCheck { get; set; }

    /// <summary>
    /// Last recorded response time in milliseconds
    /// </summary>
    public double LastResponseTimeMs { get; set; }

    /// <summary>
    /// Last known CPU usage percentage (0-100)
    /// </summary>
    public double LastCpuPercent { get; set; }

    /// <summary>
    /// Last known memory usage percentage (0-100)
    /// </summary>
    public double LastMemoryPercent { get; set; }

    /// <summary>
    /// Last known GPU memory usage percentage (0-100), if available
    /// </summary>
    public double? LastGpuMemoryPercent { get; set; }

    /// <summary>
    /// Consecutive health check failures
    /// </summary>
    public int ConsecutiveFailures { get; set; }

    /// <summary>
    /// Total requests processed (lifetime statistic)
    /// </summary>
    public long TotalRequestsProcessed { get; set; }

    public long TotalSuccessfulRequests { get; set; }

    public long TotalFailedRequests { get; set; }

    /// <summary>
    /// Average response time over recent window (in milliseconds)
    /// </summary>
    public double AverageResponseTimeMs { get; set; }

    /// <summary>
    /// Comma-separated list of models loaded on this server
    /// </summary>
    public string LoadedModels { get; set; } = string.Empty;

    /// <summary>
    /// Optional tags for server grouping/filtering (e.g., "fast,gpu,primary")
    /// </summary>
    public string Tags { get; set; } = string.Empty;

    /// <summary>
    /// Optional notes for admin reference
    /// </summary>
    public string Notes { get; set; } = string.Empty;

    /// <summary>
    /// Server type for payload formatting (e.g., "OpenAICompatible", "Ollama", "LMStudio", "VLLM")
    /// </summary>
    public string ServerType { get; set; } = "OpenAICompatible";

    /// <summary>
    /// When true, only whitelisted models can be used on this server
    /// </summary>
    public bool UseModelWhitelist { get; set; }

    /// <summary>
    /// When true, blacklisted models are excluded from this server
    /// </summary>
    public bool UseModelBlacklist { get; set; }

    /// <summary>
    /// Model configurations for this server
    /// </summary>
    public List<LlmServerModelConfigDto> ModelConfigs { get; set; } = new();

    /// <summary>
    /// Current load score (0-100, higher = more loaded)
    /// </summary>
    public double LoadScore { get; set; }

    /// <summary>
    /// Success rate as a percentage (0-100)
    /// </summary>
    public double SuccessRate { get; set; }

    /// <summary>
    /// Whether the server is currently in maintenance mode
    /// </summary>
    public bool InMaintenance => HealthStatus == "Maintenance";

    /// <summary>
    /// Context window size auto-detected from the server
    /// </summary>
    public int? DetectedContextWindow { get; set; }

    /// <summary>
    /// How the context window was detected: "server_args", "slots", "ollama_show"
    /// </summary>
    public string? ContextWindowSource { get; set; }

    /// <summary>
    /// Per-server request timeout override in seconds. Null = global default.
    /// Server-level because network/hardware latency is a property of the
    /// server, not the model. Model-level tuning lives on
    /// <see cref="LlmServerModelConfigDto"/>.
    /// </summary>
    public int? TimeoutSecondsOverride { get; set; }

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Request model for creating a new LLM server
/// </summary>
public class CreateLlmServerRequest
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [StringLength(500)]
    public string Url { get; set; } = string.Empty;

    /// <summary>
    /// Server priority (1 = highest priority). Default: 10
    /// </summary>
    [Range(1, 100)]
    public int? Priority { get; set; }

    /// <summary>
    /// Relative weight for weighted round-robin. Default: 100
    /// </summary>
    [Range(1, 1000)]
    public int? Weight { get; set; }

    /// <summary>
    /// Maximum concurrent requests this server can handle. Default: 5
    /// </summary>
    [Range(1, 100)]
    public int? MaxConcurrentRequests { get; set; }

    /// <summary>
    /// Whether this server is enabled for request routing. Default: true
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Optional tags for server grouping/filtering (e.g., "fast,gpu,primary")
    /// </summary>
    [StringLength(500)]
    public string? Tags { get; set; }

    /// <summary>
    /// Optional notes for admin reference
    /// </summary>
    [StringLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Server type for payload formatting (e.g., "OpenAICompatible", "Ollama", "LMStudio", "VLLM")
    /// </summary>
    [StringLength(50)]
    public string? ServerType { get; set; }

    /// <summary>Per-server timeout (server-scoped; model-scoped tuning lives
    /// on <see cref="UpdateLlmServerModelConfigTuningRequest"/>).</summary>
    [Range(1, 3600)]
    public int? TimeoutSecondsOverride { get; set; }
}

/// <summary>
/// Request model for updating an LLM server (all fields nullable for partial updates)
/// </summary>
public class UpdateLlmServerRequest
{
    [StringLength(100, MinimumLength = 1)]
    public string? Name { get; set; }

    [StringLength(500)]
    public string? Url { get; set; }

    /// <summary>
    /// Server priority (1 = highest priority)
    /// </summary>
    [Range(1, 100)]
    public int? Priority { get; set; }

    /// <summary>
    /// Relative weight for weighted round-robin
    /// </summary>
    [Range(1, 1000)]
    public int? Weight { get; set; }

    /// <summary>
    /// Maximum concurrent requests this server can handle
    /// </summary>
    [Range(1, 100)]
    public int? MaxConcurrentRequests { get; set; }

    /// <summary>
    /// Whether this server is enabled for request routing
    /// </summary>
    public bool? IsEnabled { get; set; }

    /// <summary>
    /// Optional tags for server grouping/filtering
    /// </summary>
    [StringLength(500)]
    public string? Tags { get; set; }

    /// <summary>
    /// Optional notes for admin reference
    /// </summary>
    [StringLength(2000)]
    public string? Notes { get; set; }

    /// <summary>
    /// Server type for payload formatting (e.g., "OpenAICompatible", "Ollama", "LMStudio", "VLLM")
    /// </summary>
    [StringLength(50)]
    public string? ServerType { get; set; }

    /// <summary>Per-server timeout override (server-scoped).
    /// Model-scoped tuning uses <see cref="UpdateLlmServerModelConfigTuningRequest"/>.</summary>
    [Range(1, 3600)]
    public int? TimeoutSecondsOverride { get; set; }
}

/// <summary>
/// Request body for <c>PUT /api/llmserver/{serverId}/models/{configId}/tuning</c>.
/// All fields nullable — omitting a field leaves the persisted value unchanged;
/// sending <c>null</c> explicitly clears the override back to inherit-global.
/// Partial-PATCH semantics, matching the rest of the admin API.
/// </summary>
public class UpdateLlmServerModelConfigTuningRequest
{
    [Range(1024, 2_000_000)]
    public int? ContextWindowOverride { get; set; }

    [Range(1, 1_000_000)]
    public int? NumPredictOverride { get; set; }

    [Range(1, 1_000_000)]
    public int? MaxTokensOverride { get; set; }

    [Range(0.0, 2.0)]
    public double? TemperatureOverride { get; set; }

    [Range(0, 1000)]
    public int? TopKOverride { get; set; }

    [Range(0.0, 1.0)]
    public double? TopPOverride { get; set; }

    /// <summary>
    /// Send true alongside a null <c>*Override</c> field to clear it.
    /// Omitting both a field and this flag leaves the persisted value untouched.
    /// </summary>
    public bool ClearOverrides { get; set; } = false;
}

/// <summary>
/// Request model for Python service to update server metrics (used by controller)
/// </summary>
public class UpdateLlmServerMetricsRequest
{
    /// <summary>
    /// Health status as string (e.g., "Healthy", "Unhealthy", "Offline", "Degraded", "Maintenance")
    /// </summary>
    public string? HealthStatus { get; set; }

    /// <summary>
    /// Last recorded response time in milliseconds
    /// </summary>
    [Range(0, double.MaxValue)]
    public double? LastResponseTimeMs { get; set; }

    /// <summary>
    /// Current CPU usage percentage (0-100)
    /// </summary>
    [Range(0, 100)]
    public double? LastCpuPercent { get; set; }

    /// <summary>
    /// Current memory usage percentage (0-100)
    /// </summary>
    [Range(0, 100)]
    public double? LastMemoryPercent { get; set; }

    /// <summary>
    /// Current GPU memory usage percentage (0-100), if available
    /// </summary>
    [Range(0, 100)]
    public double? LastGpuMemoryPercent { get; set; }

    /// <summary>
    /// Number of consecutive failures
    /// </summary>
    [Range(0, int.MaxValue)]
    public int? ConsecutiveFailures { get; set; }

    /// <summary>
    /// Total requests processed (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long? TotalRequestsProcessed { get; set; }

    /// <summary>
    /// Total successful requests (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long? TotalSuccessfulRequests { get; set; }

    /// <summary>
    /// Total failed requests (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long? TotalFailedRequests { get; set; }

    /// <summary>
    /// Average response time over recent window (in milliseconds)
    /// </summary>
    [Range(0, double.MaxValue)]
    public double? AverageResponseTimeMs { get; set; }

    /// <summary>
    /// Comma-separated list of models loaded on this server
    /// </summary>
    [StringLength(2000)]
    public string? LoadedModels { get; set; }
}

/// <summary>
/// Request model for Python service to update server metrics with typed enum
/// </summary>
public class UpdateServerMetricsRequest
{
    /// <summary>
    /// Current health status of the server
    /// </summary>
    [Required]
    public LlmServerHealthStatus HealthStatus { get; set; }

    /// <summary>
    /// Last recorded response time in milliseconds
    /// </summary>
    [Range(0, double.MaxValue)]
    public double ResponseTimeMs { get; set; }

    /// <summary>
    /// Current CPU usage percentage (0-100)
    /// </summary>
    [Range(0, 100)]
    public double CpuPercent { get; set; }

    /// <summary>
    /// Current memory usage percentage (0-100)
    /// </summary>
    [Range(0, 100)]
    public double MemoryPercent { get; set; }

    /// <summary>
    /// Current GPU memory usage percentage (0-100), if available
    /// </summary>
    [Range(0, 100)]
    public double? GpuMemoryPercent { get; set; }

    /// <summary>
    /// Current queue depth (pending requests)
    /// </summary>
    [Range(0, int.MaxValue)]
    public int QueueDepth { get; set; }

    /// <summary>
    /// Current active requests being processed
    /// </summary>
    [Range(0, int.MaxValue)]
    public int ActiveRequests { get; set; }

    /// <summary>
    /// Number of consecutive failures
    /// </summary>
    [Range(0, int.MaxValue)]
    public int ConsecutiveFailures { get; set; }

    /// <summary>
    /// Average response time over recent window (in milliseconds)
    /// </summary>
    [Range(0, double.MaxValue)]
    public double AverageResponseTimeMs { get; set; }

    /// <summary>
    /// Comma-separated list of models loaded on this server
    /// </summary>
    [StringLength(2000)]
    public string? LoadedModels { get; set; }

    /// <summary>
    /// Total requests processed (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long RequestsProcessed { get; set; }

    /// <summary>
    /// Total successful requests (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long SuccessfulRequests { get; set; }

    /// <summary>
    /// Total failed requests (cumulative)
    /// </summary>
    [Range(0, long.MaxValue)]
    public long FailedRequests { get; set; }
}

/// <summary>
/// Request model for toggling server maintenance mode
/// </summary>
public class SetMaintenanceRequest
{
    /// <summary>
    /// Whether to put the server in maintenance mode
    /// </summary>
    [Required]
    public bool InMaintenance { get; set; }
}

/// <summary>
/// Result of a server connection test (used by controller)
/// </summary>
public class LlmServerTestResult
{
    /// <summary>
    /// Whether the connection test was successful
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Server version (if available)
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    /// List of models available on the server (if available)
    /// </summary>
    public List<string>? AvailableModels { get; set; }

    /// <summary>
    /// Response time of the test request in milliseconds
    /// </summary>
    public double ResponseTimeMs { get; set; }

    /// <summary>
    /// Error message if the test failed
    /// </summary>
    public string? Error { get; set; }
}

/// <summary>
/// Result of a server connection test (alternative record-based version)
/// </summary>
public record ServerTestResult
{
    /// <summary>
    /// Whether the server is responding and healthy
    /// </summary>
    public bool IsHealthy { get; init; }

    /// <summary>
    /// Response time of the test request in milliseconds
    /// </summary>
    public double ResponseTimeMs { get; init; }

    /// <summary>
    /// Error message if the test failed
    /// </summary>
    public string? ErrorMessage { get; init; }

    /// <summary>
    /// List of models loaded on the server (if available)
    /// </summary>
    public List<string>? LoadedModels { get; init; }

    /// <summary>
    /// Server version (if available)
    /// </summary>
    public string? ServerVersion { get; init; }

    /// <summary>
    /// Timestamp when the test was performed
    /// </summary>
    public DateTime TestedAt { get; init; } = DateTime.UtcNow;
}

/// <summary>
/// Summary of all LLM servers for dashboard/monitoring views
/// </summary>
public class LlmServersSummaryDto
{
    /// <summary>
    /// Total number of configured servers
    /// </summary>
    public int TotalServers { get; set; }

    /// <summary>
    /// Number of healthy servers
    /// </summary>
    public int HealthyServers { get; set; }

    /// <summary>
    /// Number of degraded servers
    /// </summary>
    public int DegradedServers { get; set; }

    /// <summary>
    /// Number of unhealthy/offline servers
    /// </summary>
    public int UnhealthyServers { get; set; }

    /// <summary>
    /// Number of servers in maintenance mode
    /// </summary>
    public int MaintenanceServers { get; set; }

    /// <summary>
    /// Total active requests across all servers
    /// </summary>
    public int TotalActiveRequests { get; set; }

    /// <summary>
    /// Total queue depth across all servers
    /// </summary>
    public int TotalQueueDepth { get; set; }

    /// <summary>
    /// Average response time across all healthy servers (ms)
    /// </summary>
    public double AverageResponseTimeMs { get; set; }

    /// <summary>
    /// Overall success rate across all servers
    /// </summary>
    public double OverallSuccessRate { get; set; }

    /// <summary>
    /// List of all servers
    /// </summary>
    public List<LlmServerDto> Servers { get; set; } = new();
}

/// <summary>
/// Simplified DTO for Python service consumption
/// </summary>
public class LlmServerForPythonDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;

    /// <summary>Bearer token for <c>/v1/*</c> inference calls. Managed
    /// llama-server instances require this; BYO servers may leave it
    /// blank for trusted LAN deployments.</summary>
    public string? ApiKey { get; set; }

    public int Priority { get; set; }
    public int Weight { get; set; }
    public int MaxConcurrentRequests { get; set; }
    /// <summary>Resource group (null = ungrouped). Servers in the same group
    /// share a cross-server concurrency cap. See <see cref="Models.Configuration.LlmServer.ResourceGroup"/>.</summary>
    public string? ResourceGroup { get; set; }
    /// <summary>Combined concurrency cap for the resource group (null when ungrouped).</summary>
    public int? ResourceGroupMaxConcurrent { get; set; }
    public string HealthStatus { get; set; } = "Unknown";
    public double LastResponseTimeMs { get; set; }
    public double LoadScore { get; set; }
    public string LoadedModels { get; set; } = string.Empty;
    public string Tags { get; set; } = string.Empty;
    public string ServerType { get; set; } = "OpenAICompatible";
    public bool UseModelWhitelist { get; set; }
    public bool UseModelBlacklist { get; set; }

    /// <summary>Server-scoped timeout override (seconds). Null = global default.</summary>
    public int? TimeoutSecondsOverride { get; set; }

    /// <summary>Context window detected by the health monitor at server level.
    /// Kept for diagnostics; per-model context lives on each <see cref="ModelConfigForPythonDto"/>.</summary>
    public int? DetectedContextWindow { get; set; }

    public List<ModelConfigForPythonDto> ModelConfigs { get; set; } = new();
}

/// <summary>
/// Request model for batch health updates from Python health monitor
/// </summary>
public class BatchHealthUpdateItem
{
    /// <summary>
    /// Server ID to update
    /// </summary>
    public int? ServerId { get; set; }

    /// <summary>
    /// Server URL (for reference)
    /// </summary>
    public string? Url { get; set; }

    /// <summary>
    /// Whether the server is reachable
    /// </summary>
    public bool? IsReachable { get; set; }

    /// <summary>
    /// Last response time in milliseconds
    /// </summary>
    public double? ResponseTimeMs { get; set; }

    /// <summary>
    /// CPU usage percentage (0-100)
    /// </summary>
    public double? CpuPercent { get; set; }

    /// <summary>
    /// Memory usage percentage (0-100)
    /// </summary>
    public double? MemoryPercent { get; set; }

    /// <summary>
    /// GPU memory usage percentage (0-100)
    /// </summary>
    public double? GpuMemoryPercent { get; set; }

    public int? ActiveRequests { get; set; }

    public int? QueueDepth { get; set; }

    /// <summary>
    /// List of loaded model names
    /// </summary>
    public List<string>? LoadedModels { get; set; }

    /// <summary>
    /// Whether a model is currently loading
    /// </summary>
    public bool? ModelLoading { get; set; }

    /// <summary>
    /// Health status as integer (matches LlmServerHealthStatus enum)
    /// </summary>
    public int? HealthStatus { get; set; }

    /// <summary>
    /// Number of consecutive failures
    /// </summary>
    public int? ConsecutiveFailures { get; set; }

    /// <summary>
    /// Success rate (0.0 - 1.0)
    /// </summary>
    public double? SuccessRate { get; set; }

    /// <summary>
    /// Average response time in milliseconds
    /// </summary>
    public double? AvgResponseTime { get; set; }

    /// <summary>
    /// Load score (0-100)
    /// </summary>
    public double? LoadScore { get; set; }

    /// <summary>
    /// Last successful check timestamp (ISO 8601)
    /// </summary>
    public string? LastSuccess { get; set; }

    /// <summary>
    /// Last failed check timestamp (ISO 8601)
    /// </summary>
    public string? LastFailure { get; set; }

    /// <summary>
    /// Last check timestamp (ISO 8601)
    /// </summary>
    public string? LastCheck { get; set; }

    /// <summary>
    /// Server version string
    /// </summary>
    public string? ServerVersion { get; set; }

    public string? ServerName { get; set; }

    /// <summary>
    /// Server tags
    /// </summary>
    public List<string>? Tags { get; set; }

    /// <summary>
    /// Context window size auto-detected from the server
    /// </summary>
    public int? DetectedContextWindow { get; set; }

    /// <summary>
    /// How the context window was detected: "server_args", "slots", "ollama_show"
    /// </summary>
    public string? ContextWindowSource { get; set; }

    /// <summary>
    /// Per-server model tag override (different backends use different naming schemes)
    /// </summary>
    public string? ModelTag { get; set; }
}

/// <summary>
/// Request model for discovering LLM servers on the network
/// </summary>
public class DiscoverServersRequest
{
    /// <summary>
    /// Specific networks to scan (CIDR notation, e.g., "192.168.0.0/24").
    /// If not provided, auto-detects local networks.
    /// </summary>
    public List<string>? Networks { get; set; }

    /// <summary>
    /// Whether to include localhost in the discovery. Default: true
    /// </summary>
    public bool IncludeLocalhost { get; set; } = true;
}

/// <summary>
/// Response model for a discovered LLM server
/// </summary>
public class DiscoveredServer
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public string Ip { get; set; } = string.Empty;
    public string? Hostname { get; set; }
    public string? ServerVersion { get; set; }
    public List<string> AvailableModels { get; set; } = new();
    public double ResponseTimeMs { get; set; }
    public int Priority { get; set; } = 10;
    public int Weight { get; set; } = 100;
    public string Tags { get; set; } = "discovered,auto";
}

/// <summary>
/// Response model for server discovery operation
/// </summary>
public class DiscoverServersResponse
{
    public bool Success { get; set; }
    public List<DiscoveredServer> Servers { get; set; } = new();
    public List<string> NetworksScanned { get; set; } = new();
    public double ScanDurationMs { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Request model for adding a discovered server to the database
/// </summary>
public class AddDiscoveredServerRequest
{
    public string? Name { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? ServerVersion { get; set; }
    public List<string>? AvailableModels { get; set; }
    public int? Priority { get; set; }
    public int? Weight { get; set; }
    public string? Tags { get; set; }
}
