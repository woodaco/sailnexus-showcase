using System.ComponentModel.DataAnnotations;
using SailNexus.Constants;

namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for LLM tool calling features.
/// Enables LLM models to search external sources for boat information during generation.
/// </summary>
public class ToolCallingConfiguration
{
    /// <summary>
    /// Primary key
    /// </summary>
    [Key]
    public int Id { get; set; }

    // Global Settings

    /// <summary>
    /// Enable or disable tool calling globally
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Maximum number of tool calling iterations per request
    /// </summary>
    public int MaxIterations { get; set; } = 5;

    /// <summary>
    /// Maximum number of tool calls the model may request within a single iteration.
    /// If the model returns more tool_calls than this, excess calls are dropped.
    /// Must be &gt; 0 and &lt;= MaxIterations.
    /// </summary>
    public int MaxToolCallsPerIteration { get; set; } = 5;

    /// <summary>
    /// Maximum length (in characters) of a single tool's result content before truncation.
    /// Prevents a single tool returning megabytes of text that would blow the context window.
    /// </summary>
    public int MaxToolResultLength { get; set; } = 8000;

    /// <summary>
    /// Maximum tokens requested from the vision model for image analysis responses.
    /// Applies to all /api/v1/vision/* endpoints.
    /// </summary>
    public int VisionMaxTokens { get; set; } = 1024;

    /// <summary>
    /// Timeout for individual tool execution in seconds
    /// </summary>
    public int ToolTimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Minimum delay between web requests in milliseconds (rate limiting)
    /// </summary>
    public int RateLimitDelayMs { get; set; } = 1000;

    /// <summary>
    /// Maximum number of results to return per tool call
    /// </summary>
    public int MaxResultsPerTool { get; set; } = 5;

    // Individual Tool Enable/Disable

    /// <summary>
    /// Enable web search tool (general web searches)
    /// </summary>
    public bool WebSearchEnabled { get; set; } = true;

    /// <summary>
    /// Enable sailing forums search tool (CruisersForum, SailNet, etc.)
    /// </summary>
    public bool ForumsSearchEnabled { get; set; } = true;

    /// <summary>
    /// Enable boat reviews search tool (Practical Sailor, Sail Magazine, etc.)
    /// </summary>
    public bool ReviewsSearchEnabled { get; set; } = true;

    /// <summary>
    /// Enable manufacturer info search tool
    /// </summary>
    public bool ManufacturerSearchEnabled { get; set; } = true;

    /// <summary>
    /// Enable boat history search tool
    /// </summary>
    public bool HistorySearchEnabled { get; set; } = true;

    /// <summary>
    /// Enable market data search tool
    /// </summary>
    public bool MarketDataSearchEnabled { get; set; } = true;

    // Configurable Sources - Forums

    /// <summary>
    /// Comma-separated list of sailing forum domains to search.
    /// Example: "cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com"
    /// </summary>
    public string ForumDomains { get; set; } = "cruisersforum.com,sailnet.com,sailinganarchy.com,goodoldboat.com";

    /// <summary>
    /// JSON configuration for forum sources with metadata.
    /// Format: [{"domain":"cruisersforum.com","name":"Cruisers Forum","focus":"blue water cruising"}]
    /// </summary>
    public string? ForumSourcesJson { get; set; }

    // Configurable Sources - Publications/Reviews

    /// <summary>
    /// Comma-separated list of boat review publication domains.
    /// Example: "practical-sailor.com,sailmagazine.com,cruisingworld.com"
    /// </summary>
    public string PublicationDomains { get; set; } = "practical-sailor.com,sailmagazine.com,cruisingworld.com,yachtingworld.com,goodoldboat.com,sailingtoday.co.uk";

    /// <summary>
    /// JSON configuration for publication sources with metadata.
    /// Format: [{"domain":"practical-sailor.com","name":"Practical Sailor","focus":"technical reviews"}]
    /// </summary>
    public string? PublicationSourcesJson { get; set; }

    // Configurable Sources - Market Data

    /// <summary>
    /// Comma-separated list of boat market/listing site domains.
    /// Example: "yachtworld.com,boats.com,sailboatlistings.com"
    /// </summary>
    public string MarketDomains { get; set; } = "yachtworld.com,boats.com,sailboatlistings.com,boattrader.com";

    // Search Engine Settings

    /// <summary>
    /// Base URL for the SearXNG metasearch engine instance.
    /// SearXNG provides aggregated search results from multiple engines via JSON API.
    /// Comes from SEARXNG_BASE_URL (see <see cref="SearxngDefaults"/>).
    /// </summary>
    public string SearxngBaseUrl { get; set; } = SearxngDefaults.ResolveBaseUrl();

    // Search Behavior Settings

    /// <summary>
    /// User agent string to use for web requests
    /// </summary>
    public string UserAgent { get; set; } = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36";

    /// <summary>
    /// Enable content fetching from search result URLs (slower but more detailed)
    /// </summary>
    public bool FetchPageContent { get; set; } = false;

    /// <summary>
    /// Maximum length of page content to fetch (characters)
    /// </summary>
    public int MaxPageContentLength { get; set; } = 5000;

    // Model Settings

    /// <summary>
    /// Comma-separated list of model name patterns known to support tool calling.
    /// Used for validation when RequireCompatibleModel is true.
    /// These are pattern prefixes - e.g., "llama3" matches "llama3:8b", "llama3.1:70b", etc.
    /// </summary>
    public string ToolCallingModelPatterns { get; set; } = "llama3,mistral,mixtral,qwen2,qwen3,command-r,firefunction,granite,hermes";

    /// <summary>
    /// If true, only allow tool calling with models that match ToolCallingModelPatterns.
    /// If false, allow any model (may have inconsistent results with non-compatible models).
    /// </summary>
    public bool RequireCompatibleModel { get; set; } = true;

    // Logging & Debugging

    /// <summary>
    /// Enable detailed logging of tool calls and results
    /// </summary>
    public bool DetailedLoggingEnabled { get; set; } = true;

    /// <summary>
    /// Log full tool call arguments (may include sensitive data)
    /// </summary>
    public bool LogToolArguments { get; set; } = true;

    /// <summary>
    /// Log full tool results (can be verbose)
    /// </summary>
    public bool LogToolResults { get; set; } = false;

    // Timestamps

    /// <summary>
    /// When this configuration was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this configuration was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User who last updated this configuration
    /// </summary>
    public string? UpdatedBy { get; set; }
}
