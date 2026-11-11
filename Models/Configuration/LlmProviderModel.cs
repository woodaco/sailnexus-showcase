namespace SailNexus.Models.Configuration;

/// <summary>
/// Represents a specific model available from an LLM provider.
/// Tracks capabilities, context window size, and per-model pricing.
/// </summary>
public class LlmProviderModel
{
    public int Id { get; set; }

    /// <summary>
    /// Foreign key to the parent provider
    /// </summary>
    public int ProviderId { get; set; }

    /// <summary>
    /// Model identifier as used in API calls (e.g., "gpt-4o", "claude-sonnet-4-20250514", "llama3:8b")
    /// </summary>
    public string ModelId { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable display name (e.g., "GPT-4o", "Claude 3.5 Sonnet")
    /// </summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Model capabilities (text, vision, embeddings, function calling)
    /// </summary>
    public LlmModelCapability Capabilities { get; set; } = LlmModelCapability.Text;

    /// <summary>
    /// Maximum context window size in tokens (null = unknown/unlimited)
    /// </summary>
    public int? ContextWindowSize { get; set; }

    /// <summary>
    /// Maximum output tokens for this model (null = uses context window or provider default)
    /// </summary>
    public int? MaxOutputTokens { get; set; }

    /// <summary>
    /// Input token cost per 1000 tokens (overrides provider default)
    /// </summary>
    public decimal? InputCostPer1k { get; set; }

    /// <summary>
    /// Output token cost per 1000 tokens (overrides provider default)
    /// </summary>
    public decimal? OutputCostPer1k { get; set; }

    /// <summary>
    /// Whether this model is enabled for use
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Whether this is the default model for general text operations
    /// </summary>
    public bool IsDefaultText { get; set; } = false;

    /// <summary>
    /// Whether this is the default model for vision operations
    /// </summary>
    public bool IsDefaultVision { get; set; } = false;

    /// <summary>
    /// Whether this is the default model for embedding operations
    /// </summary>
    public bool IsDefaultEmbedding { get; set; } = false;

    /// <summary>
    /// Priority for model selection ordering within this provider (lower = higher priority).
    /// When multiple models match an operation type, lower priority wins.
    /// </summary>
    public int Priority { get; set; } = 10;

    /// <summary>
    /// Embedding dimension size (for embedding models)
    /// </summary>
    public int? EmbeddingDimension { get; set; }

    /// <summary>
    /// Additional notes about this model
    /// </summary>
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property
    public virtual LlmProvider Provider { get; set; } = null!;
}

/// <summary>
/// Capabilities of an LLM model (flags enum for multiple capabilities)
/// </summary>
[Flags]
public enum LlmModelCapability
{
    /// <summary>No capabilities specified</summary>
    None = 0,

    /// <summary>Text generation/chat completion</summary>
    Text = 1,

    /// <summary>Vision/image understanding</summary>
    Vision = 2,

    /// <summary>Embedding generation</summary>
    Embeddings = 4,

    /// <summary>Function/tool calling</summary>
    FunctionCalling = 8,

    /// <summary>JSON mode output</summary>
    JsonMode = 16,

    /// <summary>Streaming support</summary>
    Streaming = 32
}
