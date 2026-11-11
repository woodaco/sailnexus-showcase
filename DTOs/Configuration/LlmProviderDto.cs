using SailNexus.Models.Configuration;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO representing an LLM provider configuration.
/// Supports local LLM servers, cloud APIs (OpenAI, Anthropic), and custom endpoints.
/// </summary>
public class LlmProviderDto
{
    public int Id { get; set; }

    /// <summary>
    /// Human-readable name for the provider
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Type of provider (Local, OpenAI, Anthropic, AzureOpenAI, OpenAICompatible)
    /// </summary>
    public string ProviderType { get; set; } = "Local";

    /// <summary>
    /// Base URL for the API
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Whether an API key is configured in the environment
    /// </summary>
    public bool HasApiKey { get; set; }

    /// <summary>
    /// The configuration key used to look up the API key (e.g., "LlmProviders:OpenAI:ApiKey")
    /// </summary>
    public string? ApiKeyConfigKey { get; set; }

    /// <summary>
    /// Whether this provider is enabled
    /// </summary>
    public bool IsEnabled { get; set; }

    /// <summary>
    /// Whether this is the default provider
    /// </summary>
    public bool IsDefault { get; set; }

    /// <summary>
    /// Priority for failover ordering (1 = highest)
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Default model ID for this provider
    /// </summary>
    public string? DefaultModelId { get; set; }

    /// <summary>
    /// OpenAI Organization ID
    /// </summary>
    public string? OrganizationId { get; set; }

    public string? AzureDeploymentName { get; set; }

    public string? AzureApiVersion { get; set; }

    public int? RateLimitRequestsPerMinute { get; set; }

    public int? RateLimitTokensPerMinute { get; set; }

    public int? MaxConcurrentRequests { get; set; }

    /// <summary>
    /// Default input cost per 1000 tokens
    /// </summary>
    public decimal? DefaultInputCostPer1k { get; set; }

    /// <summary>
    /// Default output cost per 1000 tokens
    /// </summary>
    public decimal? DefaultOutputCostPer1k { get; set; }

    /// <summary>
    /// Maximum retries on failure
    /// </summary>
    public int MaxRetries { get; set; }

    /// <summary>
    /// Request timeout in seconds
    /// </summary>
    public int TimeoutSeconds { get; set; }

    /// <summary>
    /// Admin notes
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Number of servers (for Local provider type)
    /// </summary>
    public int ServerCount { get; set; }

    /// <summary>
    /// Number of available models
    /// </summary>
    public int ModelCount { get; set; }

    /// <summary>
    /// Available models for this provider
    /// </summary>
    public List<LlmProviderModelDto> AvailableModels { get; set; } = new();

    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// DTO for an LLM model available from a provider
/// </summary>
public class LlmProviderModelDto
{
    public int Id { get; set; }
    public int ProviderId { get; set; }
    public string ModelId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Capabilities { get; set; } = "Text"; // Comma-separated capabilities
    public int? ContextWindowSize { get; set; }
    public int? MaxOutputTokens { get; set; }
    public decimal? InputCostPer1k { get; set; }
    public decimal? OutputCostPer1k { get; set; }
    public bool IsEnabled { get; set; }
    public bool IsDefaultText { get; set; }
    public bool IsDefaultVision { get; set; }
    public bool IsDefaultEmbedding { get; set; }
    public int Priority { get; set; }
    public int? EmbeddingDimension { get; set; }
    public string? Notes { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>
/// Request for creating a new LLM provider
/// </summary>
public class CreateLlmProviderRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string Name { get; set; } = string.Empty;

    [Required]
    public string ProviderType { get; set; } = "Local";

    [StringLength(500)]
    [Url]
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Configuration key for looking up the API key from environment.
    /// If null, defaults based on ProviderType (e.g., "OPENAI_API_KEY" → "LlmProviders:OpenAI:ApiKey").
    /// Only needed for OpenAICompatible providers or custom configurations.
    /// </summary>
    [StringLength(200)]
    public string? ApiKeyConfigKey { get; set; }

    public bool? IsEnabled { get; set; }
    public bool? IsDefault { get; set; }

    [Range(1, 100)]
    public int? Priority { get; set; }

    [StringLength(200)]
    public string? DefaultModelId { get; set; }

    [StringLength(200)]
    public string? OrganizationId { get; set; }

    [StringLength(200)]
    public string? AzureDeploymentName { get; set; }

    [StringLength(50)]
    public string? AzureApiVersion { get; set; }

    [Range(1, 10000)]
    public int? RateLimitRequestsPerMinute { get; set; }

    [Range(1, 10000000)]
    public int? RateLimitTokensPerMinute { get; set; }

    public int? MaxConcurrentRequests { get; set; }

    [Range(0, 1000)]
    public decimal? DefaultInputCostPer1k { get; set; }

    [Range(0, 1000)]
    public decimal? DefaultOutputCostPer1k { get; set; }

    [Range(0, 10)]
    public int? MaxRetries { get; set; }

    [Range(10, 600)]
    public int? TimeoutSeconds { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Request for updating an LLM provider (partial updates supported)
/// </summary>
public class UpdateLlmProviderRequest
{
    [StringLength(200, MinimumLength = 1)]
    public string? Name { get; set; }

    [StringLength(500)]
    [Url]
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Configuration key for looking up the API key from environment.
    /// If null, defaults based on ProviderType.
    /// Pass empty string to clear the config key.
    /// </summary>
    [StringLength(200)]
    public string? ApiKeyConfigKey { get; set; }

    public bool? IsEnabled { get; set; }
    public bool? IsDefault { get; set; }

    [Range(1, 100)]
    public int? Priority { get; set; }

    [StringLength(200)]
    public string? DefaultModelId { get; set; }

    [StringLength(200)]
    public string? OrganizationId { get; set; }

    [StringLength(200)]
    public string? AzureDeploymentName { get; set; }

    [StringLength(50)]
    public string? AzureApiVersion { get; set; }

    [Range(1, 10000)]
    public int? RateLimitRequestsPerMinute { get; set; }

    [Range(1, 10000000)]
    public int? RateLimitTokensPerMinute { get; set; }

    public int? MaxConcurrentRequests { get; set; }

    [Range(0, 1000)]
    public decimal? DefaultInputCostPer1k { get; set; }

    [Range(0, 1000)]
    public decimal? DefaultOutputCostPer1k { get; set; }

    [Range(0, 10)]
    public int? MaxRetries { get; set; }

    [Range(10, 600)]
    public int? TimeoutSeconds { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Request for creating/updating a model for a provider
/// </summary>
public class UpsertLlmProviderModelRequest
{
    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string ModelId { get; set; } = string.Empty;

    [Required]
    [StringLength(200, MinimumLength = 1)]
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// Comma-separated capabilities (Text, Vision, Embeddings, FunctionCalling, JsonMode, Streaming)
    /// </summary>
    public string? Capabilities { get; set; }

    public int? ContextWindowSize { get; set; }
    public int? MaxOutputTokens { get; set; }
    public decimal? InputCostPer1k { get; set; }
    public decimal? OutputCostPer1k { get; set; }
    public bool? IsEnabled { get; set; }
    public bool? IsDefaultText { get; set; }
    public bool? IsDefaultVision { get; set; }
    public bool? IsDefaultEmbedding { get; set; }
    public int? Priority { get; set; }
    public int? EmbeddingDimension { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }
}

/// <summary>
/// Result of testing a provider connection
/// </summary>
public class LlmProviderTestResult
{
    public bool Success { get; set; }
    public string? Message { get; set; }
    public double ResponseTimeMs { get; set; }
    public List<string>? AvailableModels { get; set; }
    public string? Error { get; set; }
    public string? ErrorDetails { get; set; }
}

/// <summary>
/// Simplified DTO for Python service consumption
/// </summary>
public class LlmProviderForPythonDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ProviderType { get; set; } = "Local";
    public string? BaseUrl { get; set; }

    /// <summary>
    /// Decrypted API key for Python service (only sent to internal Python service)
    /// </summary>
    public string? ApiKey { get; set; }

    public bool IsEnabled { get; set; }
    public bool IsDefault { get; set; }
    public int Priority { get; set; }
    public string? DefaultModelId { get; set; }
    public string? OrganizationId { get; set; }
    public string? AzureDeploymentName { get; set; }
    public string? AzureApiVersion { get; set; }
    public int? RateLimitRequestsPerMinute { get; set; }
    public int? RateLimitTokensPerMinute { get; set; }

    public int? MaxConcurrentRequests { get; set; }
    public decimal? DefaultInputCostPer1k { get; set; }
    public decimal? DefaultOutputCostPer1k { get; set; }
    public int MaxRetries { get; set; }
    public int TimeoutSeconds { get; set; }

    /// <summary>
    /// Available models for this provider
    /// </summary>
    public List<LlmProviderModelForPythonDto> Models { get; set; } = new();
}

/// <summary>
/// Simplified model DTO for Python service
/// </summary>
public class LlmProviderModelForPythonDto
{
    public string ModelId { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Capabilities { get; set; } = "Text";
    public int? ContextWindowSize { get; set; }
    public int? MaxOutputTokens { get; set; }
    public decimal? InputCostPer1k { get; set; }
    public decimal? OutputCostPer1k { get; set; }
    public bool IsDefaultText { get; set; }
    public bool IsDefaultVision { get; set; }
    public bool IsDefaultEmbedding { get; set; }
    public int Priority { get; set; }
    public int? EmbeddingDimension { get; set; }
}

/// <summary>
/// Summary of all providers for dashboard
/// </summary>
public class LlmProvidersSummaryDto
{
    public int TotalProviders { get; set; }
    public int EnabledProviders { get; set; }
    public int LocalProviders { get; set; }
    public int CloudProviders { get; set; }
    public string? DefaultProviderName { get; set; }
    public List<LlmProviderDto> Providers { get; set; } = new();
}

/// <summary>
/// Summary of LLM usage/costs for a time period
/// </summary>
public class LlmUsageSummaryDto
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }

    /// <summary>
    /// Total number of requests
    /// </summary>
    public int TotalRequests { get; set; }

    /// <summary>
    /// Number of successful requests
    /// </summary>
    public int SuccessfulRequests { get; set; }

    /// <summary>
    /// Number of failed requests
    /// </summary>
    public int FailedRequests { get; set; }

    /// <summary>
    /// Total prompt/input tokens
    /// </summary>
    public long TotalPromptTokens { get; set; }

    /// <summary>
    /// Total completion/output tokens
    /// </summary>
    public long TotalCompletionTokens { get; set; }

    /// <summary>
    /// Total tokens (prompt + completion)
    /// </summary>
    public long TotalTokens { get; set; }

    public decimal TotalInputCost { get; set; }

    public decimal TotalOutputCost { get; set; }

    /// <summary>
    /// Total cost (input + output)
    /// </summary>
    public decimal TotalCost { get; set; }

    /// <summary>
    /// Average request duration in milliseconds
    /// </summary>
    public double AverageDurationMs { get; set; }

    /// <summary>
    /// Breakdown by provider
    /// </summary>
    public List<LlmUsageByProviderDto> ByProvider { get; set; } = new();

    /// <summary>
    /// Breakdown by model
    /// </summary>
    public List<LlmUsageByModelDto> ByModel { get; set; } = new();

    /// <summary>
    /// Breakdown by operation type
    /// </summary>
    public List<LlmUsageByOperationDto> ByOperation { get; set; } = new();
}

public class LlmUsageByProviderDto
{
    public int ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public int RequestCount { get; set; }
    public long TotalTokens { get; set; }
    public decimal TotalCost { get; set; }
}

public class LlmUsageByModelDto
{
    public string ModelId { get; set; } = string.Empty;
    public int RequestCount { get; set; }
    public long TotalTokens { get; set; }
    public decimal TotalCost { get; set; }
}

public class LlmUsageByOperationDto
{
    public string OperationType { get; set; } = string.Empty;
    public int RequestCount { get; set; }
    public long TotalTokens { get; set; }
    public decimal TotalCost { get; set; }
}
