using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Pure-function projections from <see cref="LlmProvider"/> and
/// <see cref="LlmProviderModel"/> entities onto their DTOs, plus the
/// shared config-key resolver and capability-flag helpers. Lifted out
/// of the original <c>LlmProviderController</c> partial so the three
/// per-resource controllers (Crud / Operations / Python) all share one
/// mapping definition.
/// </summary>
internal static class LlmProviderMapping
{
    public static LlmProviderDto MapToDto(LlmProvider provider, IConfiguration configuration)
    {
        var configKey = GetApiKeyConfigKey(provider);
        var hasApiKey = !string.IsNullOrEmpty(configKey) && !string.IsNullOrEmpty(configuration[configKey]);

        return new LlmProviderDto
        {
            Id = provider.Id,
            Name = provider.Name,
            ProviderType = provider.ProviderType.ToString(),
            BaseUrl = provider.BaseUrl,
            HasApiKey = hasApiKey,
            ApiKeyConfigKey = configKey,
            IsEnabled = provider.IsEnabled,
            IsDefault = provider.IsDefault,
            Priority = provider.Priority,
            DefaultModelId = provider.DefaultModelId,
            OrganizationId = provider.OrganizationId,
            AzureDeploymentName = provider.AzureDeploymentName,
            AzureApiVersion = provider.AzureApiVersion,
            RateLimitRequestsPerMinute = provider.RateLimitRequestsPerMinute,
            RateLimitTokensPerMinute = provider.RateLimitTokensPerMinute,
            MaxConcurrentRequests = provider.MaxConcurrentRequests,
            DefaultInputCostPer1k = provider.DefaultInputCostPer1k,
            DefaultOutputCostPer1k = provider.DefaultOutputCostPer1k,
            MaxRetries = provider.MaxRetries,
            TimeoutSeconds = provider.TimeoutSeconds,
            Notes = provider.Notes,
            ServerCount = provider.Servers?.Count ?? 0,
            ModelCount = provider.AvailableModels?.Count ?? 0,
            AvailableModels = provider.AvailableModels?.Select(MapModelToDto).ToList() ?? new(),
            CreatedAt = provider.CreatedAt,
            UpdatedAt = provider.UpdatedAt
        };
    }

    public static LlmProviderModelDto MapModelToDto(LlmProviderModel model)
    {
        return new LlmProviderModelDto
        {
            Id = model.Id,
            ProviderId = model.ProviderId,
            ModelId = model.ModelId,
            DisplayName = model.DisplayName,
            Capabilities = string.Join(",", GetCapabilityStrings(model.Capabilities)),
            ContextWindowSize = model.ContextWindowSize,
            MaxOutputTokens = model.MaxOutputTokens,
            InputCostPer1k = model.InputCostPer1k,
            OutputCostPer1k = model.OutputCostPer1k,
            IsEnabled = model.IsEnabled,
            IsDefaultText = model.IsDefaultText,
            IsDefaultVision = model.IsDefaultVision,
            IsDefaultEmbedding = model.IsDefaultEmbedding,
            Priority = model.Priority,
            EmbeddingDimension = model.EmbeddingDimension,
            Notes = model.Notes,
            CreatedAt = model.CreatedAt,
            UpdatedAt = model.UpdatedAt
        };
    }

    public static LlmProviderForPythonDto MapToForPythonDto(LlmProvider provider, IConfiguration configuration)
    {
        // Read API key from configuration based on provider type
        var configKey = GetApiKeyConfigKey(provider);
        var apiKey = !string.IsNullOrEmpty(configKey) ? configuration[configKey] : null;

        return new LlmProviderForPythonDto
        {
            Id = provider.Id,
            Name = provider.Name,
            ProviderType = provider.ProviderType.ToString(),
            BaseUrl = provider.BaseUrl,
            ApiKey = apiKey,
            IsEnabled = provider.IsEnabled,
            IsDefault = provider.IsDefault,
            Priority = provider.Priority,
            DefaultModelId = provider.DefaultModelId,
            OrganizationId = provider.OrganizationId,
            AzureDeploymentName = provider.AzureDeploymentName,
            AzureApiVersion = provider.AzureApiVersion,
            RateLimitRequestsPerMinute = provider.RateLimitRequestsPerMinute,
            RateLimitTokensPerMinute = provider.RateLimitTokensPerMinute,
            MaxConcurrentRequests = provider.MaxConcurrentRequests,
            DefaultInputCostPer1k = provider.DefaultInputCostPer1k,
            DefaultOutputCostPer1k = provider.DefaultOutputCostPer1k,
            MaxRetries = provider.MaxRetries,
            TimeoutSeconds = provider.TimeoutSeconds,
            Models = provider.AvailableModels?
                .Where(m => m.IsEnabled)
                .Select(m => new LlmProviderModelForPythonDto
                {
                    ModelId = m.ModelId,
                    DisplayName = m.DisplayName,
                    Capabilities = string.Join(",", GetCapabilityStrings(m.Capabilities)),
                    ContextWindowSize = m.ContextWindowSize,
                    MaxOutputTokens = m.MaxOutputTokens,
                    InputCostPer1k = m.InputCostPer1k,
                    OutputCostPer1k = m.OutputCostPer1k,
                    IsDefaultText = m.IsDefaultText,
                    IsDefaultVision = m.IsDefaultVision,
                    IsDefaultEmbedding = m.IsDefaultEmbedding,
                    Priority = m.Priority,
                    EmbeddingDimension = m.EmbeddingDimension
                }).ToList() ?? new()
        };
    }

    public static IEnumerable<string> GetCapabilityStrings(LlmModelCapability capabilities)
    {
        if (capabilities.HasFlag(LlmModelCapability.Text)) yield return "Text";
        if (capabilities.HasFlag(LlmModelCapability.Vision)) yield return "Vision";
        if (capabilities.HasFlag(LlmModelCapability.Embeddings)) yield return "Embeddings";
        if (capabilities.HasFlag(LlmModelCapability.FunctionCalling)) yield return "FunctionCalling";
        if (capabilities.HasFlag(LlmModelCapability.JsonMode)) yield return "JsonMode";
        if (capabilities.HasFlag(LlmModelCapability.Streaming)) yield return "Streaming";
    }

    public static bool IsValidProviderType(string providerType)
    {
        return Enum.TryParse<LlmProviderType>(providerType, true, out _);
    }

    /// <summary>
    /// Gets the configuration key for looking up the API key based on provider type.
    /// Uses custom ApiKeyConfigKey if set, otherwise defaults based on provider type.
    /// </summary>
    public static string? GetApiKeyConfigKey(LlmProvider provider)
    {
        // If custom config key is set, use it
        if (!string.IsNullOrEmpty(provider.ApiKeyConfigKey))
        {
            return provider.ApiKeyConfigKey;
        }

        // Default config keys based on provider type
        return provider.ProviderType switch
        {
            LlmProviderType.OpenAI => "LlmProviders:OpenAI:ApiKey",
            LlmProviderType.Anthropic => "LlmProviders:Anthropic:ApiKey",
            LlmProviderType.AzureOpenAI => "LlmProviders:AzureOpenAI:ApiKey",
            LlmProviderType.OpenAICompatible => provider.ApiKeyConfigKey, // Must be set explicitly
            LlmProviderType.Local => null, // Local providers don't use API keys
            _ => null
        };
    }
}
