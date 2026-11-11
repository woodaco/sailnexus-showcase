using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Request body for the Python service's /api/v1/llm/research-boat endpoint.
/// Uses tool-calling with 6 research tools to gather boat information.
/// </summary>
public class BoatResearchRequest
{
    /// <summary>Boat manufacturer (e.g., "Catalina")</summary>
    [JsonPropertyName("boat_make")]
    public string BoatMake { get; set; } = "";

    /// <summary>Boat model (e.g., "27")</summary>
    [JsonPropertyName("boat_model")]
    public string BoatModel { get; set; } = "";

    /// <summary>Optional specific research question to focus the research</summary>
    [JsonPropertyName("research_question")]
    public string? ResearchQuestion { get; set; }

    /// <summary>Optional year introduced for more targeted research</summary>
    [JsonPropertyName("year")]
    public int? Year { get; set; }

    /// <summary>Include sailing forum search results (default: true)</summary>
    [JsonPropertyName("include_forums")]
    public bool IncludeForums { get; set; } = true;

    /// <summary>Include boat review search results (default: true)</summary>
    [JsonPropertyName("include_reviews")]
    public bool IncludeReviews { get; set; } = true;

    /// <summary>Include boat history search results (default: true)</summary>
    [JsonPropertyName("include_history")]
    public bool IncludeHistory { get; set; } = true;

    /// <summary>Include market data search results (default: false - slower)</summary>
    [JsonPropertyName("include_market")]
    public bool IncludeMarket { get; set; } = false;

    /// <summary>Maximum tool-calling iterations before stopping (default: 3)</summary>
    [JsonPropertyName("max_iterations")]
    public int MaxIterations { get; set; } = 3;
}

/// <summary>
/// Response from the Python service's /api/v1/llm/research-boat endpoint.
/// Contains research summary, sources, and tool execution details.
/// </summary>
public class BoatResearchResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("boat_make")]
    public string BoatMake { get; set; } = "";

    [JsonPropertyName("boat_model")]
    public string BoatModel { get; set; } = "";

    [JsonPropertyName("year")]
    public int? Year { get; set; }

    [JsonPropertyName("research_question")]
    public string? ResearchQuestion { get; set; }

    /// <summary>AI-generated summary of the research findings</summary>
    [JsonPropertyName("summary")]
    public string Summary { get; set; } = "";

    /// <summary>List of source types that were searched (e.g., "forums", "reviews", "history")</summary>
    [JsonPropertyName("sources_searched")]
    public List<string> SourcesSearched { get; set; } = new();

    /// <summary>Details of each tool call made during research</summary>
    [JsonPropertyName("tool_calls")]
    public List<ToolCallInfo> ToolCalls { get; set; } = new();

    /// <summary>Results from each tool execution</summary>
    [JsonPropertyName("tool_results")]
    public List<ToolResultInfo> ToolResults { get; set; } = new();

    /// <summary>Number of agentic iterations completed</summary>
    [JsonPropertyName("iterations")]
    public int Iterations { get; set; }

    /// <summary>Total tokens used across all LLM calls</summary>
    [JsonPropertyName("total_tokens")]
    public int TotalTokens { get; set; }

    /// <summary>Error message if success is false</summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }

    /// <summary>Warning message (e.g., if some tools failed but research still completed)</summary>
    [JsonPropertyName("warning")]
    public string? Warning { get; set; }
}

/// <summary>
/// Information about a tool call made during research.
/// </summary>
public class ToolCallInfo
{
    /// <summary>Which iteration this tool was called in (1-indexed)</summary>
    [JsonPropertyName("iteration")]
    public int Iteration { get; set; }

    /// <summary>Name of the tool called (e.g., "search_sailing_forums")</summary>
    [JsonPropertyName("tool_name")]
    public string ToolName { get; set; } = "";

    /// <summary>Arguments passed to the tool</summary>
    [JsonPropertyName("arguments")]
    public Dictionary<string, object>? Arguments { get; set; }
}

/// <summary>
/// Result from a tool execution during research.
/// </summary>
public class ToolResultInfo
{
    /// <summary>Which iteration this result came from (1-indexed)</summary>
    [JsonPropertyName("iteration")]
    public int Iteration { get; set; }

    /// <summary>Name of the tool that was executed</summary>
    [JsonPropertyName("tool_name")]
    public string ToolName { get; set; } = "";

    /// <summary>Whether the tool execution succeeded</summary>
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    /// <summary>The result data from the tool (structure varies by tool)</summary>
    [JsonPropertyName("result")]
    public object? Result { get; set; }

    /// <summary>Error message if success is false</summary>
    [JsonPropertyName("error")]
    public string? Error { get; set; }
}
