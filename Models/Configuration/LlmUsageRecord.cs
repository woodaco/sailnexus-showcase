namespace SailNexus.Models.Configuration;

/// <summary>
/// Records LLM API usage for cost tracking and analytics.
/// Each record represents a single API call with token counts and calculated costs.
/// </summary>
public class LlmUsageRecord
{
    public long Id { get; set; }

    /// <summary>
    /// Foreign key to the provider used
    /// </summary>
    public int ProviderId { get; set; }

    /// <summary>
    /// Model ID used for this request (e.g., "gpt-4o", "claude-sonnet-4-20250514")
    /// </summary>
    public string ModelId { get; set; } = string.Empty;

    /// <summary>
    /// Type of operation (e.g., "generate", "extract", "analyze", "embed", "vision")
    /// </summary>
    public string OperationType { get; set; } = string.Empty;

    /// <summary>
    /// Number of input/prompt tokens
    /// </summary>
    public int PromptTokens { get; set; }

    /// <summary>
    /// Number of output/completion tokens
    /// </summary>
    public int CompletionTokens { get; set; }

    /// <summary>
    /// Total tokens (prompt + completion)
    /// </summary>
    public int TotalTokens { get; set; }

    /// <summary>
    /// Calculated cost for input tokens: (PromptTokens / 1000) * InputCostPer1k
    /// </summary>
    public decimal InputCost { get; set; }

    /// <summary>
    /// Calculated cost for output tokens: (CompletionTokens / 1000) * OutputCostPer1k
    /// </summary>
    public decimal OutputCost { get; set; }

    /// <summary>
    /// Total cost (InputCost + OutputCost)
    /// </summary>
    public decimal TotalCost { get; set; }

    /// <summary>
    /// Optional link to LlmRequestLog.RequestId for detailed request tracking
    /// </summary>
    public string? RequestId { get; set; }

    /// <summary>
    /// Optional user ID if the request was triggered by a specific user
    /// </summary>
    public int? UserId { get; set; }

    /// <summary>
    /// Request duration in milliseconds
    /// </summary>
    public long DurationMs { get; set; }

    /// <summary>
    /// Whether the request was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// Error message if the request failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Input cost per 1k tokens at time of request (for historical accuracy)
    /// </summary>
    public decimal? InputCostPer1kAtTime { get; set; }

    /// <summary>
    /// Output cost per 1k tokens at time of request (for historical accuracy)
    /// </summary>
    public decimal? OutputCostPer1kAtTime { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    public virtual LlmProvider Provider { get; set; } = null!;
    public virtual User? User { get; set; }
}
