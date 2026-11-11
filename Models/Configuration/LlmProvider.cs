namespace SailNexus.Models.Configuration;

/// <summary>
/// Represents an LLM provider configuration (local servers, cloud APIs, etc.)
/// Supports local LLM servers, OpenAI, Anthropic, Azure OpenAI, and custom OpenAI-compatible endpoints.
/// </summary>
public class LlmProvider
{
    public int Id { get; set; }

    /// <summary>
    /// Human-readable name for the provider (e.g., "OpenAI Production", "Local LLM Cluster")
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of provider which determines API format and authentication
    /// </summary>
    public LlmProviderType ProviderType { get; set; } = LlmProviderType.Local;

    /// <summary>
    /// Base URL for the API (e.g., "https://api.openai.com", "http://localhost:1234")
    /// For Local type, this is optional as URLs are managed via LlmServers
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Configuration key for looking up the API key from environment/configuration.
    /// If null, defaults based on ProviderType (e.g., "LlmProviders:OpenAI:ApiKey").
    /// Used for OpenAICompatible or custom providers to specify a custom env var name.
    /// </summary>
    public string? ApiKeyConfigKey { get; set; }

    /// <summary>
    /// Whether this provider is enabled for use
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Whether this is the default provider for LLM operations
    /// </summary>
    public bool IsDefault { get; set; } = false;

    /// <summary>
    /// Priority for failover ordering (1 = highest priority)
    /// </summary>
    public int Priority { get; set; } = 10;

    /// <summary>
    /// Default model to use with this provider (e.g., "gpt-4o", "claude-sonnet-4-20250514")
    /// </summary>
    public string? DefaultModelId { get; set; }

    /// <summary>
    /// OpenAI Organization ID (for OpenAI provider type)
    /// </summary>
    public string? OrganizationId { get; set; }

    /// <summary>
    /// Azure OpenAI deployment name (for AzureOpenAI provider type)
    /// </summary>
    public string? AzureDeploymentName { get; set; }

    /// <summary>
    /// Azure OpenAI API version (for AzureOpenAI provider type)
    /// </summary>
    public string? AzureApiVersion { get; set; }

    /// <summary>
    /// Requests per minute rate limit (null = no limit)
    /// </summary>
    public int? RateLimitRequestsPerMinute { get; set; }

    /// <summary>
    /// Tokens per minute rate limit (null = no limit)
    /// </summary>
    public int? RateLimitTokensPerMinute { get; set; }

    /// <summary>
    /// Hard instantaneous concurrency ceiling for this provider — the most
    /// requests the scraper will have in flight at once (distinct from the
    /// per-minute rate limits). Null → the worker derives a ceiling from
    /// RateLimitRequestsPerMinute. Prevents a wide fan-out from firing N
    /// simultaneous HTTP requests at the provider.
    /// </summary>
    public int? MaxConcurrentRequests { get; set; }

    /// <summary>
    /// Default input token cost per 1000 tokens (for cost tracking)
    /// </summary>
    public decimal? DefaultInputCostPer1k { get; set; }

    /// <summary>
    /// Default output token cost per 1000 tokens (for cost tracking)
    /// </summary>
    public decimal? DefaultOutputCostPer1k { get; set; }

    /// <summary>
    /// Maximum retries on transient failures
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Request timeout in seconds
    /// </summary>
    public int TimeoutSeconds { get; set; } = 120;

    /// <summary>
    /// Optional notes for admin reference
    /// </summary>
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties

    /// <summary>
    /// For Local provider type: associated LlmServers for load balancing
    /// </summary>
    public virtual ICollection<LlmServer> Servers { get; set; } = new List<LlmServer>();

    /// <summary>
    /// Available models for this provider
    /// </summary>
    public virtual ICollection<LlmProviderModel> AvailableModels { get; set; } = new List<LlmProviderModel>();

    /// <summary>
    /// Usage records for cost tracking
    /// </summary>
    public virtual ICollection<LlmUsageRecord> UsageRecords { get; set; } = new List<LlmUsageRecord>();
}

/// <summary>
/// Type of LLM provider which determines API format and authentication method
/// </summary>
public enum LlmProviderType
{
    /// <summary>
    /// Local LLM servers (vLLM, LocalAI, etc.) using OpenAI-compatible endpoint
    /// </summary>
    Local = 0,

    /// <summary>
    /// OpenAI API (api.openai.com) using /v1/chat/completions
    /// </summary>
    OpenAI = 1,

    /// <summary>
    /// Anthropic API (api.anthropic.com) using /v1/messages
    /// </summary>
    Anthropic = 2,

    /// <summary>
    /// Azure OpenAI Service with deployment-based routing
    /// </summary>
    AzureOpenAI = 3,

    /// <summary>
    /// Custom OpenAI-compatible endpoint (e.g., Together AI, Groq, local vLLM)
    /// </summary>
    OpenAICompatible = 4
}
