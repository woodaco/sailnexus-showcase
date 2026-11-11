namespace SailNexus.Models.Configuration;

/// <summary>
/// A single entry in a routing chain for a model type. Each model type
/// (Text, Embedding, Vision) can have an ordered chain of local servers
/// and cloud providers tried in priority order.
/// </summary>
public class ModelTypeRoute
{
    public int Id { get; set; }

    public LlmModelType ModelType { get; set; }

    public RouteTargetType TargetType { get; set; }

    public int? ServerId { get; set; }

    public int? ProviderId { get; set; }

    /// <summary>
    /// Optional model identifier for this specific server/provider.
    /// For local servers: model name (e.g. "llama3:70b").
    /// For cloud providers: provider model ID (e.g. "gpt-4o-mini").
    /// When null, falls back to global model (local) or provider default (cloud).
    /// </summary>
    public string? ModelId { get; set; }

    /// <summary>
    /// Priority ordering within the chain (1 = highest priority, tried first).
    /// Assigned automatically based on list position during save.
    /// </summary>
    public int Priority { get; set; } = 10;

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual LlmServer? Server { get; set; }

    public virtual LlmProvider? Provider { get; set; }
}

public enum RouteTargetType
{
    LocalServer = 0,
    CloudProvider = 1
}
