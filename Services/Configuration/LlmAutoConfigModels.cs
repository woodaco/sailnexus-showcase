namespace SailNexus.Services.Configuration;

/// <summary>
/// Result of auto-configuration operation
/// </summary>
public class AutoConfigResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";

    /// <summary>Text generation model that was configured (null if not found)</summary>
    public string? SelectedTextModel { get; set; }

    /// <summary>Vision model that was configured (null if not found)</summary>
    public string? SelectedVisionModel { get; set; }

    /// <summary>Embedding model that was configured (null if not found)</summary>
    public string? SelectedEmbeddingModel { get; set; }

    /// <summary>Detected embedding dimension (0 if not detected)</summary>
    public int EmbeddingDimension { get; set; }

    /// <summary>All models discovered across all servers</summary>
    public List<string> DiscoveredModels { get; set; } = new();

    /// <summary>Warning messages (e.g., missing preferred models)</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>Number of LlmServerModelConfig entries created/updated</summary>
    public int ModelsConfigured { get; set; }
}

/// <summary>
/// Information about a discovered model on an LLM server
/// </summary>
public class DiscoveredModel
{
    public string Name { get; set; } = "";
    public string ServerName { get; set; } = "";
    public string ServerUrl { get; set; } = "";
    public int ServerId { get; set; }
    public LlmModelTypeDetected DetectedType { get; set; }
    public long SizeBytes { get; set; }
    public string? Family { get; set; }
    public string? ParameterSize { get; set; }
    public int? EmbeddingDimension { get; set; }
}

/// <summary>
/// Detected model type for auto-configuration. Flags allow multiple capabilities.
/// </summary>
[Flags]
public enum LlmModelTypeDetected
{
    Unknown = 0,
    TextGeneration = 1,
    Embedding = 2,
    Vision = 4,
    ToolCalling = 8
}

/// <summary>
/// Result of testing all LLM servers and registering their models
/// </summary>
public class ServerModelRegistrationResult
{
    /// <summary>Overall success (at least one server reachable)</summary>
    public bool Success { get; set; }

    /// <summary>Summary message for logging</summary>
    public string Message { get; set; } = "";

    /// <summary>Total number of servers tested</summary>
    public int TotalServers { get; set; }

    /// <summary>Number of servers that responded successfully</summary>
    public int ReachableServers { get; set; }

    /// <summary>Number of servers that failed to respond</summary>
    public int UnreachableServers { get; set; }

    /// <summary>Total models discovered across all servers</summary>
    public int TotalModelsDiscovered { get; set; }

    /// <summary>Number of new model configs created in LlmServerModelConfig table</summary>
    public int ModelsRegistered { get; set; }

    /// <summary>Per-server details</summary>
    public List<ServerRegistrationDetail> ServerDetails { get; set; } = new();
}

/// <summary>
/// Details about a single server's test and model registration
/// </summary>
public class ServerRegistrationDetail
{
    /// <summary>Server ID</summary>
    public int ServerId { get; set; }

    /// <summary>Server name</summary>
    public string ServerName { get; set; } = "";

    /// <summary>Server URL</summary>
    public string ServerUrl { get; set; } = "";

    /// <summary>Whether the server was reachable</summary>
    public bool IsReachable { get; set; }

    /// <summary>Response time in milliseconds (0 if unreachable)</summary>
    public double ResponseTimeMs { get; set; }

    /// <summary>Models found on this server</summary>
    public List<string> ModelsFound { get; set; } = new();

    /// <summary>Number of new model configs created for this server</summary>
    public int ModelsRegistered { get; set; }

    /// <summary>Error message if server was unreachable</summary>
    public string? ErrorMessage { get; set; }
}
