namespace SailNexus.Models.Configuration;

/// <summary>
/// Per-server model configuration: allows whitelist/blacklist control and
/// classifies the model's capability (text, embedding, vision, tool-calling).
/// </summary>
public class LlmServerModelConfig
{
    public int Id { get; set; }

    public int ServerId { get; set; }

    /// <summary>Model name (e.g., "llama3:8b", "nomic-embed-text").</summary>
    public string ModelName { get; set; } = string.Empty;

    public LlmModelType ModelType { get; set; } = LlmModelType.Unknown;

    public LlmModelListMode ListMode { get; set; } = LlmModelListMode.None;

    public bool IsEnabled { get; set; } = true;

    /// <summary>Lower = higher priority for model selection.</summary>
    public int Priority { get; set; } = 10;

    public string? Notes { get; set; }

    // Per-model parameter overrides. Each is nullable — null = inherit
    // the global LlmConfiguration value. Tuning params are model properties,
    // not server properties: different models on the same server have
    // different native contexts, sampling sweet spots, and output lengths.
    // Resolved at request time by
    // scraper_service/transport/server_config_resolver.py::resolve().

    /// <summary>Per-model context window override (Ollama: becomes num_ctx).</summary>
    public int? ContextWindowOverride { get; set; }

    public int? NumPredictOverride { get; set; }

    public int? MaxTokensOverride { get; set; }

    public double? TemperatureOverride { get; set; }

    public int? TopKOverride { get; set; }

    public double? TopPOverride { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual LlmServer Server { get; set; } = null!;
}

/// <summary>
/// Capability flags for an LLM model. Flags allow a model to serve multiple
/// roles (e.g. a model that handles both text generation and vision).
/// </summary>
[Flags]
public enum LlmModelType
{
    Unknown = 0,
    TextGeneration = 1,
    Embedding = 2,
    Vision = 4,
    ToolCalling = 8
}

public enum LlmModelListMode
{
    None = 0,
    Whitelist = 1,
    Blacklist = 2
}
