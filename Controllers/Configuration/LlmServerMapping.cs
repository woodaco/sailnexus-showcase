using SailNexus.DTOs.Configuration;
using SailNexus.Models.Configuration;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Pure-function projections from <see cref="LlmServer"/> and
/// <see cref="LlmServerModelConfig"/> entities onto their DTOs. Lifted out
/// of the original <c>LlmServerController</c> partial so the four
/// per-resource controllers (Servers / Discovery / Operations / Models)
/// and <c>LlmServerBroadcaster</c> all share one mapping definition.
/// </summary>
internal static class LlmServerMapping
{
    public static LlmServerDto MapToDto(LlmServer server)
    {
        return new LlmServerDto
        {
            Id = server.Id,
            Name = server.Name,
            Url = server.Url,
            Priority = server.Priority,
            Weight = server.Weight,
            MaxConcurrentRequests = server.MaxConcurrentRequests,
            IsEnabled = server.IsEnabled,
            OperatorEnabled = server.OperatorEnabled,
            HealthStatus = server.HealthStatus.ToString(),
            LastHealthCheck = server.LastHealthCheck,
            LastResponseTimeMs = server.LastResponseTimeMs,
            LastCpuPercent = server.LastCpuPercent,
            LastMemoryPercent = server.LastMemoryPercent,
            LastGpuMemoryPercent = server.LastGpuMemoryPercent,
            ConsecutiveFailures = server.ConsecutiveFailures,
            TotalRequestsProcessed = server.TotalRequestsProcessed,
            TotalSuccessfulRequests = server.TotalSuccessfulRequests,
            TotalFailedRequests = server.TotalFailedRequests,
            AverageResponseTimeMs = server.AverageResponseTimeMs,
            LoadedModels = server.LoadedModels,
            Tags = server.Tags,
            Notes = server.Notes,
            ServerType = server.ServerType.ToString(),
            UseModelWhitelist = server.UseModelWhitelist,
            UseModelBlacklist = server.UseModelBlacklist,
            ModelConfigs = server.ModelConfigs?.Select(MapModelConfigToDto).ToList() ?? new List<LlmServerModelConfigDto>(),
            LoadScore = server.CalculateLoadScore(),
            SuccessRate = server.SuccessRate,
            DetectedContextWindow = server.DetectedContextWindow,
            ContextWindowSource = server.ContextWindowSource,
            TimeoutSecondsOverride = server.TimeoutSecondsOverride,
            CreatedAt = server.CreatedAt,
            UpdatedAt = server.UpdatedAt
        };
    }

    public static LlmServerModelConfigDto MapModelConfigToDto(LlmServerModelConfig config)
    {
        return new LlmServerModelConfigDto
        {
            Id = config.Id,
            ServerId = config.ServerId,
            ModelName = config.ModelName,
            ModelType = config.ModelType.ToString(),
            ListMode = config.ListMode.ToString(),
            IsEnabled = config.IsEnabled,
            Priority = config.Priority,
            Notes = config.Notes,
            ContextWindowOverride = config.ContextWindowOverride,
            NumPredictOverride = config.NumPredictOverride,
            MaxTokensOverride = config.MaxTokensOverride,
            TemperatureOverride = config.TemperatureOverride,
            TopKOverride = config.TopKOverride,
            TopPOverride = config.TopPOverride,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt
        };
    }
}
