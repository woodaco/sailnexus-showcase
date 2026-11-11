using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Integration;
using System.Net.Http.Json;
using System.Text.Json;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class ToolCallingConfigurationController : ApiControllerBase
{
    private readonly IToolCallingConfigurationManager _configurationManager;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<ToolCallingConfigurationController> _logger;

    // Model patterns that are known to support tool calling well
    private static readonly string[] DefaultToolCallingPatterns = new[]
    {
        "llama3", "mistral", "mixtral", "qwen2", "qwen3",
        "command-r", "firefunction", "granite", "hermes"
    };

    public ToolCallingConfigurationController(
        IToolCallingConfigurationManager configurationManager,
        IPythonScraperHttpClient pythonClient,
        ILogger<ToolCallingConfigurationController> logger)
    {
        _configurationManager = configurationManager;
        _pythonClient = pythonClient;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<ToolCallingConfigurationDto>>> GetConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.GetToolCallingConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<ToolCallingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting tool calling configuration");
            return StatusCode(500, ApiResponse<ToolCallingConfigurationDto>.InternalError("Failed to get tool calling configuration"));
        }
    }

    /// <summary>
    /// Service-to-service variant of <see cref="GetConfiguration"/> for the
    /// Python scraper. Same payload; API-key authentication instead of the
    /// admin-role auth the root endpoint enforces.
    ///
    /// <para>
    /// Python's <see cref="ToolCallingConfigurationLoader"/> calls this once
    /// at startup and on hot-reload. Previously the Python code hit the root
    /// endpoint and fell back to environment defaults on the 401 response —
    /// silently losing admin-UI-configured tool toggles until a restart with
    /// correct env vars.
    /// </para>
    /// </summary>
    [HttpGet("python")]
    [Authorize(AuthenticationSchemes = PolicyNames.ApiKeyScheme)]
    public async Task<ActionResult<ToolCallingConfigurationDto>> GetConfigurationForPython(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.GetToolCallingConfigurationAsync(cancellationToken);
            return Ok(MapToDto(config));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting tool calling configuration for Python service");
            return StatusCode(500, new { error = "Failed to get tool calling configuration" });
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<ToolCallingConfigurationDto>>> UpdateConfiguration(
        [FromBody] UpdateToolCallingConfigurationRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.UpdateToolCallingConfigurationAsync(request, User.Identity?.Name, cancellationToken);
            _logger.LogInformation("Tool calling configuration updated by {User}", User.Identity?.Name);
            return Ok(ApiResponse<ToolCallingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating tool calling configuration");
            return StatusCode(500, ApiResponse<ToolCallingConfigurationDto>.InternalError("Failed to update tool calling configuration"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<ToolCallingConfigurationDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.ResetToolCallingConfigurationAsync(User.Identity?.Name, cancellationToken);
            _logger.LogInformation("Tool calling configuration reset to defaults by {User}", User.Identity?.Name);
            return Ok(ApiResponse<ToolCallingConfigurationDto>.Ok(MapToDto(config)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting tool calling configuration");
            return StatusCode(500, ApiResponse<ToolCallingConfigurationDto>.InternalError("Failed to reset tool calling configuration"));
        }
    }

    [HttpGet("tools")]
    public async Task<ActionResult<ApiResponse<object>>> GetAvailableTools(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.GetToolCallingConfigurationAsync(cancellationToken);

            // Fetch the canonical tool registry from Python (single source of
            // truth lives in scraper_service/tools/definitions/tools.py).
            // The local config drives the *enabled* flag, but the registry
            // shape (names, descriptions) is owned by Python so it can grow
            // without a coordinated .NET deploy.
            using var http = _pythonClient.CreateClient(TimeSpan.FromSeconds(10));
            using var response = await http.GetAsync(_pythonClient.BuildUrl("/tools"), cancellationToken);
            response.EnsureSuccessStatusCode();

            var registry = await response.Content
                .ReadFromJsonAsync<PythonAvailableToolsResponse>(cancellationToken: cancellationToken);

            if (registry is null || registry.Tools is null)
            {
                _logger.LogWarning("Python /tools returned empty registry");
                return StatusCode(502, ApiResponse<object>.Fail("Tool registry unavailable from worker", "BAD_GATEWAY"));
            }

            var enabledMap = BuildEnabledMap(config);
            var tools = registry.Tools
                .Select(t =>
                {
                    var name = ExtractToolName(t);
                    var desc = ExtractToolDescription(t);
                    var enabled = enabledMap.TryGetValue(name, out var e) ? e : true;
                    return new { name, description = desc, enabled };
                })
                .ToArray();

            return Ok(ApiResponse<object>.Ok(new
            {
                globalEnabled = config.IsEnabled,
                tools = tools,
                totalEnabled = tools.Count(t => t.enabled && config.IsEnabled)
            }));
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Failed to fetch tool registry from Python");
            return StatusCode(502, ApiResponse<object>.Fail("Tool registry unavailable from worker", "BAD_GATEWAY"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting available tools");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to get available tools"));
        }
    }

    private static Dictionary<string, bool> BuildEnabledMap(ToolCallingConfiguration config) =>
        new()
        {
            ["web_search"] = config.WebSearchEnabled,
            ["search_sailing_forums"] = config.ForumsSearchEnabled,
            ["search_boat_reviews"] = config.ReviewsSearchEnabled,
            ["search_manufacturer_info"] = config.ManufacturerSearchEnabled,
            ["search_boat_history"] = config.HistorySearchEnabled,
            ["search_market_data"] = config.MarketDataSearchEnabled,
        };

    // OpenAI-format tools come back as {"type":"function","function":{"name":...,"description":...}}.
    // The registry endpoint returns them in that shape; pull the inner fields.
    private static string ExtractToolName(JsonElement tool)
    {
        if (tool.ValueKind == JsonValueKind.Object
            && tool.TryGetProperty("function", out var fn)
            && fn.TryGetProperty("name", out var n))
        {
            return n.GetString() ?? "";
        }
        return tool.TryGetProperty("name", out var direct) ? direct.GetString() ?? "" : "";
    }

    private static string ExtractToolDescription(JsonElement tool)
    {
        if (tool.ValueKind == JsonValueKind.Object
            && tool.TryGetProperty("function", out var fn)
            && fn.TryGetProperty("description", out var d))
        {
            return d.GetString() ?? "";
        }
        return tool.TryGetProperty("description", out var direct) ? direct.GetString() ?? "" : "";
    }

    private sealed record PythonAvailableToolsResponse(
        bool Success,
        List<JsonElement>? Tools,
        int? ToolCount,
        string? Error);

    [HttpGet("patterns")]
    public async Task<ActionResult<ApiResponse<object>>> GetToolCallingPatterns(CancellationToken cancellationToken = default)
    {
        try
        {
            var config = await _configurationManager.GetToolCallingConfigurationAsync(cancellationToken);
            var patterns = GetToolCallingPatterns(config);

            return Ok(ApiResponse<object>.Ok(new
            {
                patterns = patterns,
                requireCompatibleModel = config.RequireCompatibleModel,
                notes = "These are model name prefixes. A model like 'llama3.1:8b' matches the pattern 'llama3'."
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting tool calling patterns");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to get tool calling patterns"));
        }
    }

    // Helper methods

    private static ToolCallingConfigurationDto MapToDto(ToolCallingConfiguration config)
    {
        return new ToolCallingConfigurationDto
        {
            Id = config.Id,
            IsEnabled = config.IsEnabled,
            MaxIterations = config.MaxIterations,
            MaxToolCallsPerIteration = config.MaxToolCallsPerIteration,
            MaxToolResultLength = config.MaxToolResultLength,
            VisionMaxTokens = config.VisionMaxTokens,
            ToolTimeoutSeconds = config.ToolTimeoutSeconds,
            RateLimitDelayMs = config.RateLimitDelayMs,
            MaxResultsPerTool = config.MaxResultsPerTool,
            // Tool enables
            WebSearchEnabled = config.WebSearchEnabled,
            ForumsSearchEnabled = config.ForumsSearchEnabled,
            ReviewsSearchEnabled = config.ReviewsSearchEnabled,
            ManufacturerSearchEnabled = config.ManufacturerSearchEnabled,
            HistorySearchEnabled = config.HistorySearchEnabled,
            MarketDataSearchEnabled = config.MarketDataSearchEnabled,
            ForumDomains = config.ForumDomains,
            ForumSourcesJson = config.ForumSourcesJson,
            PublicationDomains = config.PublicationDomains,
            PublicationSourcesJson = config.PublicationSourcesJson,
            MarketDomains = config.MarketDomains,
            SearxngBaseUrl = config.SearxngBaseUrl,
            UserAgent = config.UserAgent,
            FetchPageContent = config.FetchPageContent,
            MaxPageContentLength = config.MaxPageContentLength,
            ToolCallingModelPatterns = config.ToolCallingModelPatterns,
            RequireCompatibleModel = config.RequireCompatibleModel,
            DetailedLoggingEnabled = config.DetailedLoggingEnabled,
            LogToolArguments = config.LogToolArguments,
            LogToolResults = config.LogToolResults,
            CreatedAt = config.CreatedAt,
            UpdatedAt = config.UpdatedAt,
            UpdatedBy = config.UpdatedBy
        };
    }

    private static List<string> GetToolCallingPatterns(ToolCallingConfiguration? config)
    {
        if (config == null || string.IsNullOrEmpty(config.ToolCallingModelPatterns))
        {
            return DefaultToolCallingPatterns.ToList();
        }

        return config.ToolCallingModelPatterns
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();
    }
}
