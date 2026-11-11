namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for LlmRequestLog responses
/// </summary>
public class LlmRequestLogDto
{
    public long Id { get; set; }
    public string RequestId { get; set; } = string.Empty;

    // Server info
    public int? ServerId { get; set; }
    public string ServerUrl { get; set; } = string.Empty;
    public string? ServerName { get; set; }

    // Request details
    public DateTime RequestTimestamp { get; set; }
    public string Model { get; set; } = string.Empty;
    public string OperationType { get; set; } = "generate";
    public string? PromptPreview { get; set; }
    public string? FullPrompt { get; set; }
    public string? SystemPrompt { get; set; }

    // Model parameters
    public double? Temperature { get; set; }
    public int? TopK { get; set; }
    public double? TopP { get; set; }
    public int? MaxTokens { get; set; }
    public int? ContextWindowSize { get; set; }

    // Response details
    public string? ResponsePreview { get; set; }
    public string? FullResponse { get; set; }
    public DateTime? ResponseTimestamp { get; set; }

    // Token metrics
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? TotalTokens { get; set; }

    // Timing metrics
    public double? QueueWaitMs { get; set; }
    public double? GenerationMs { get; set; }
    public double? TotalDurationMs { get; set; }

    // Status
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCode { get; set; }

    // Retry info
    public int RetryAttempt { get; set; }
    public List<string>? TriedServers { get; set; }

    // Timeout diagnostics (populated on failures)
    public string? TimeoutPhase { get; set; }
    public double? ElapsedBeforeTimeoutMs { get; set; }
    public double? ConfiguredTimeoutMs { get; set; }
    public string? ModelLoadingStatus { get; set; }
    public string? ServerState { get; set; }
    public int? PromptSizeChars { get; set; }
    public string? ErrorDetails { get; set; }
}

/// <summary>
/// Lightweight DTO for list views (excludes full prompt/response)
/// </summary>
public class LlmRequestLogSummaryDto
{
    public long Id { get; set; }
    public string RequestId { get; set; } = string.Empty;
    public int? ServerId { get; set; }
    public string ServerUrl { get; set; } = string.Empty;
    public string? ServerName { get; set; }
    public DateTime RequestTimestamp { get; set; }
    public string Model { get; set; } = string.Empty;
    public string OperationType { get; set; } = "generate";
    public string? PromptPreview { get; set; }
    public string? ResponsePreview { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? ThinkingTokens { get; set; }
    public int? OutputTokens { get; set; }
    public double? TotalDurationMs { get; set; }
    public bool Success { get; set; }
    public string? ErrorCode { get; set; }
    public int RetryAttempt { get; set; }

    // Key diagnostic fields for quick error analysis
    public string? TimeoutPhase { get; set; }
    public double? ElapsedBeforeTimeoutMs { get; set; }
    public string? ModelLoadingStatus { get; set; }
    public int? PromptSizeChars { get; set; }
    public string? ErrorDetails { get; set; }
}

/// <summary>
/// Request from Python service to create a log entry
/// </summary>
public class CreateLlmRequestLogRequest
{
    public string RequestId { get; set; } = string.Empty;
    public int? ServerId { get; set; }
    public string ServerUrl { get; set; } = string.Empty;
    public string? ServerName { get; set; }
    public string Model { get; set; } = string.Empty;
    public string OperationType { get; set; } = "generate";
    public string? Prompt { get; set; }
    public string? SystemPrompt { get; set; }
    public double? Temperature { get; set; }
    public int? TopK { get; set; }
    public double? TopP { get; set; }
    public int? MaxTokens { get; set; }
    public int? ContextWindowSize { get; set; }
    public string? Response { get; set; }
    public int? PromptTokens { get; set; }
    public int? CompletionTokens { get; set; }
    public int? ThinkingTokens { get; set; }
    public int? OutputTokens { get; set; }
    public double? QueueWaitMs { get; set; }
    public double? GenerationMs { get; set; }
    public double? TotalDurationMs { get; set; }
    public long? LlmTotalDurationNs { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCode { get; set; }
    public int RetryAttempt { get; set; } = 1;
    public List<string>? TriedServers { get; set; }
    public DateTime? Timestamp { get; set; }

    // Timeout diagnostics (populated on failures)
    public string? TimeoutPhase { get; set; }
    public double? ElapsedBeforeTimeoutMs { get; set; }
    public double? ConfiguredTimeoutMs { get; set; }
    public string? ModelLoadingStatus { get; set; }
    public string? ServerState { get; set; }
    public int? PromptSizeChars { get; set; }
    public string? ErrorDetails { get; set; }
}

/// <summary>
/// Batch request for efficient log insertion
/// </summary>
public class BatchCreateLlmRequestLogsRequest
{
    public List<CreateLlmRequestLogRequest> Logs { get; set; } = new();
}

/// <summary>
/// Query parameters for log retrieval
/// </summary>
public class LlmRequestLogQueryParams
{
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 50;
    public int? ServerId { get; set; }
    public string? Model { get; set; }
    public string? OperationType { get; set; }
    public bool? Success { get; set; }
    public string? ErrorCode { get; set; }
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string? SortBy { get; set; } = "RequestTimestamp";
    public bool SortDescending { get; set; } = true;
}

/// <summary>
/// Paginated response for log queries
/// </summary>
public class LlmRequestLogPagedResponse
{
    public List<LlmRequestLogSummaryDto> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int Page { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}

/// <summary>
/// Aggregated statistics for a server
/// </summary>
public class LlmServerStatsDto
{
    public int? ServerId { get; set; }
    public string? ServerName { get; set; }
    public string? ServerUrl { get; set; }

    // Request counts
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
    public double SuccessRate { get; set; }

    // Token metrics
    public long TotalPromptTokens { get; set; }
    public long TotalCompletionTokens { get; set; }
    public double AvgPromptTokens { get; set; }
    public double AvgCompletionTokens { get; set; }

    // Timing metrics
    public double AvgQueueWaitMs { get; set; }
    public double AvgGenerationMs { get; set; }
    public double AvgTotalDurationMs { get; set; }
    public double MinDurationMs { get; set; }
    public double MaxDurationMs { get; set; }

    // Error breakdown
    public Dictionary<string, int> ErrorsByCode { get; set; } = new();

    // Model breakdown
    public Dictionary<string, ModelUsageStats> ModelStats { get; set; } = new();

    // Time range
    public DateTime? OldestRequest { get; set; }
    public DateTime? NewestRequest { get; set; }
}

/// <summary>
/// Statistics for a specific model
/// </summary>
public class ModelUsageStats
{
    public string Model { get; set; } = string.Empty;
    public long RequestCount { get; set; }
    public long TotalPromptTokens { get; set; }
    public long TotalCompletionTokens { get; set; }
    public double AvgDurationMs { get; set; }
    public double SuccessRate { get; set; }
}

/// <summary>
/// Overall statistics summary
/// </summary>
public class LlmOverallStatsDto
{
    public long TotalRequests { get; set; }
    public long TotalSuccessful { get; set; }
    public long TotalFailed { get; set; }
    public double OverallSuccessRate { get; set; }
    public long TotalPromptTokens { get; set; }
    public long TotalCompletionTokens { get; set; }
    public double AvgDurationMs { get; set; }
    public int ActiveServers { get; set; }
    public List<LlmServerStatsDto> ServerStats { get; set; } = new();
    public Dictionary<string, ModelUsageStats> ModelStats { get; set; } = new();
    public Dictionary<string, int> ErrorsByCode { get; set; } = new();
    public Dictionary<string, int> RequestsByOperationType { get; set; } = new();
}

/// <summary>
/// DTO for LlmServerHealthLog
/// </summary>
public class LlmServerHealthLogDto
{
    public long Id { get; set; }
    public int ServerId { get; set; }
    public string? ServerName { get; set; }
    public DateTime Timestamp { get; set; }
    public string HealthStatus { get; set; } = "Unknown";
    public double? CpuPercent { get; set; }
    public double? MemoryPercent { get; set; }
    public double? GpuMemoryPercent { get; set; }
    public int QueueDepth { get; set; }
    public int ActiveRequests { get; set; }
    public double LoadScore { get; set; }
    public double ResponseTimeMs { get; set; }
    public double SuccessRate { get; set; }
    public List<string>? LoadedModels { get; set; }
    public bool IsModelLoading { get; set; }
}

/// <summary>
/// Request to create a health log entry (from Python service)
/// </summary>
public class CreateLlmServerHealthLogRequest
{
    public int ServerId { get; set; }
    public int HealthStatus { get; set; }
    public double? CpuPercent { get; set; }
    public double? MemoryPercent { get; set; }
    public double? GpuMemoryPercent { get; set; }
    public int QueueDepth { get; set; }
    public int ActiveRequests { get; set; }
    public double LoadScore { get; set; }
    public double ResponseTimeMs { get; set; }
    public double SuccessRate { get; set; }
    public List<string>? LoadedModels { get; set; }
    public bool IsModelLoading { get; set; }
}

/// <summary>
/// Batch request for health log insertion
/// </summary>
public class BatchCreateLlmServerHealthLogsRequest
{
    public List<CreateLlmServerHealthLogRequest> Logs { get; set; } = new();
}
