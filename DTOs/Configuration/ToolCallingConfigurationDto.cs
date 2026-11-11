namespace SailNexus.DTOs.Configuration;

/// <summary>
/// DTO for tool calling configuration response
/// </summary>
public class ToolCallingConfigurationDto
{
    public int Id { get; set; }

    // Global Settings
    public bool IsEnabled { get; set; }
    public int MaxIterations { get; set; }
    public int MaxToolCallsPerIteration { get; set; }
    public int MaxToolResultLength { get; set; }
    public int VisionMaxTokens { get; set; }
    public int ToolTimeoutSeconds { get; set; }
    public int RateLimitDelayMs { get; set; }
    public int MaxResultsPerTool { get; set; }

    // Individual Tool Enable/Disable
    public bool WebSearchEnabled { get; set; }
    public bool ForumsSearchEnabled { get; set; }
    public bool ReviewsSearchEnabled { get; set; }
    public bool ManufacturerSearchEnabled { get; set; }
    public bool HistorySearchEnabled { get; set; }
    public bool MarketDataSearchEnabled { get; set; }

    // Configurable Sources
    public string ForumDomains { get; set; } = "";
    public string? ForumSourcesJson { get; set; }
    public string PublicationDomains { get; set; } = "";
    public string? PublicationSourcesJson { get; set; }
    public string MarketDomains { get; set; } = "";

    // Search Engine
    public string SearxngBaseUrl { get; set; } = "";

    // Search Behavior
    public string UserAgent { get; set; } = "";
    public bool FetchPageContent { get; set; }
    public int MaxPageContentLength { get; set; }

    // Model Settings
    public string ToolCallingModelPatterns { get; set; } = "";
    public bool RequireCompatibleModel { get; set; }

    // Logging
    public bool DetailedLoggingEnabled { get; set; }
    public bool LogToolArguments { get; set; }
    public bool LogToolResults { get; set; }

    // Timestamps
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string? UpdatedBy { get; set; }
}

/// <summary>
/// Request DTO for updating tool calling configuration.
/// All properties are nullable to allow partial updates.
/// </summary>
public class UpdateToolCallingConfigurationRequest
{
    // Global Settings
    public bool? IsEnabled { get; set; }
    public int? MaxIterations { get; set; }
    public int? MaxToolCallsPerIteration { get; set; }
    public int? MaxToolResultLength { get; set; }
    public int? VisionMaxTokens { get; set; }
    public int? ToolTimeoutSeconds { get; set; }
    public int? RateLimitDelayMs { get; set; }
    public int? MaxResultsPerTool { get; set; }

    // Individual Tool Enable/Disable
    public bool? WebSearchEnabled { get; set; }
    public bool? ForumsSearchEnabled { get; set; }
    public bool? ReviewsSearchEnabled { get; set; }
    public bool? ManufacturerSearchEnabled { get; set; }
    public bool? HistorySearchEnabled { get; set; }
    public bool? MarketDataSearchEnabled { get; set; }

    // Configurable Sources
    public string? ForumDomains { get; set; }
    public string? ForumSourcesJson { get; set; }
    public string? PublicationDomains { get; set; }
    public string? PublicationSourcesJson { get; set; }
    public string? MarketDomains { get; set; }

    // Search Engine
    public string? SearxngBaseUrl { get; set; }

    // Search Behavior
    public string? UserAgent { get; set; }
    public bool? FetchPageContent { get; set; }
    public int? MaxPageContentLength { get; set; }

    // Model Settings
    public string? ToolCallingModelPatterns { get; set; }
    public bool? RequireCompatibleModel { get; set; }

    // Logging
    public bool? DetailedLoggingEnabled { get; set; }
    public bool? LogToolArguments { get; set; }
    public bool? LogToolResults { get; set; }
}

public class ForumSourceConfig
{
    public string Domain { get; set; } = "";
    public string Name { get; set; } = "";
    public string Focus { get; set; } = "";
}

public class PublicationSourceConfig
{
    public string Domain { get; set; } = "";
    public string Name { get; set; } = "";
    public string Focus { get; set; } = "";
}
