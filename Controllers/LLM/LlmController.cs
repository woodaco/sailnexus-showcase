using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Services.Configuration;
using SailNexus.Services.Integration;
using System.Text.Json;

namespace SailNexus.Controllers.LLM;

/// <summary>
/// Controller for LLM operations including tool-calling research.
/// PRO+ SUBSCRIPTION REQUIRED for AI-powered endpoints.
/// </summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LlmController : ControllerBase
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILlmSearchAndExtractClient _llmSearch;
    private readonly ILogger<LlmController> _logger;
    private readonly IConfiguration _configuration;

    public LlmController(
        IHttpClientFactory httpClientFactory,
        IDatabaseConfigurationProvider configProvider,
        ILlmSearchAndExtractClient llmSearch,
        ILogger<LlmController> logger,
        IConfiguration configuration)
    {
        _httpClientFactory = httpClientFactory;
        _configProvider = configProvider;
        _llmSearch = llmSearch;
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// Research a boat using AI tool calling to search forums, reviews, and more.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [HttpPost("research-boat")]
    [Authorize]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<object>>> ResearchBoat([FromBody] BoatResearchRequest request)
    {
        try
        {
            _logger.LogInformation("Starting boat research for {Make} {Model}", request.BoatMake, request.BoatModel);

            // Route through ILlmSearchAndExtractClient so the ToolCalling
            // capability header is applied and the Python router filters to
            // tool-calling-capable workers. The client's internal HTTP
            // plumbing also drops us into the same retry-free path every
            // other LLM request uses — no caller-side retry.
            var result = await _llmSearch.ResearchBoatAsync(request);
            if (!result.Success)
            {
                _logger.LogWarning(
                    "Research failed for {Make} {Model}: {Error}",
                    request.BoatMake, request.BoatModel, result.Error);
                return StatusCode(502, ApiResponse<object>.Fail("Research request failed", "BAD_GATEWAY", result.Error));
            }
            return Ok(ApiResponse<object>.Ok(result));
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Research request timed out");
            return StatusCode(504, ApiResponse<object>.Fail("Research request timed out", "GATEWAY_TIMEOUT"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during boat research");
            return StatusCode(500, ApiResponse<object>.InternalError("Internal server error during research"));
        }
    }

    /// <summary>
    /// Generate text with tool calling enabled.
    /// PRO+ SUBSCRIPTION REQUIRED.
    /// </summary>
    [HttpPost("generate-with-tools")]
    [Authorize]
    [RequireSubscriptionFeature(SubscriptionFeatures.AI)]
    public async Task<ActionResult<ApiResponse<JsonElement>>> GenerateWithTools([FromBody] GenerateWithToolsRequest request)
    {
        try
        {
            _logger.LogInformation("Starting generation with tools");

            var pythonServiceUrl = await GetPythonServiceUrlAsync();
            if (string.IsNullOrEmpty(pythonServiceUrl))
            {
                return StatusCode(503, ApiResponse<JsonElement>.ServiceUnavailable("Python service URL not configured"));
            }

            var client = _httpClientFactory.CreateClient("PythonScraperManager");
            client.BaseAddress = new Uri(pythonServiceUrl);

            // Get timeout from database configuration (use boat research timeout for tool-calling operations)
            var llmConfig = await _configProvider.GetLlmConfigurationAsync();
            client.Timeout = TimeSpan.FromSeconds(llmConfig.BoatResearchTimeoutSeconds);

            var pythonRequest = new
            {
                prompt = request.Prompt,
                server_name = request.ServerName,
                model = request.Model,
                max_iterations = request.MaxIterations,
                enabled_tools = request.EnabledTools
            };

            var content = new StringContent(
                JsonSerializer.Serialize(pythonRequest),
                System.Text.Encoding.UTF8,
                "application/json"
            );

            // Tool-calling requests must land on a worker whose model
            // supports tool_calling — attach the router envelope headers
            // so the router filters to the right capability.
            var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/llm/generate-with-tools")
            {
                Content = content,
            };
            httpRequest.Headers.TryAddWithoutValidation("X-Llm-Capability", "ToolCalling");
            httpRequest.Headers.TryAddWithoutValidation("X-Llm-Priority", "Interactive");
            httpRequest.Headers.TryAddWithoutValidation(
                "X-Llm-Deadline-Ms",
                (llmConfig.BoatResearchTimeoutSeconds * 1000).ToString());
            var response = await client.SendAsync(httpRequest);

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);
                return Ok(ApiResponse<JsonElement>.Ok(result));
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Generation failed: {StatusCode} - {Error}", response.StatusCode, errorContent);
                return StatusCode((int)response.StatusCode, ApiResponse<JsonElement>.Fail("Generation request failed", "GENERATION_FAILED", errorContent));
            }
        }
        catch (TaskCanceledException)
        {
            _logger.LogWarning("Generation request timed out");
            return StatusCode(504, ApiResponse<JsonElement>.Fail("Generation request timed out", "GATEWAY_TIMEOUT"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during generation with tools");
            return StatusCode(500, ApiResponse<JsonElement>.InternalError("Internal server error during generation"));
        }
    }

    [HttpGet("tools")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<JsonElement>>> GetTools()
    {
        try
        {
            var pythonServiceUrl = await GetPythonServiceUrlAsync();
            if (string.IsNullOrEmpty(pythonServiceUrl))
            {
                return StatusCode(503, ApiResponse<JsonElement>.ServiceUnavailable("Python service URL not configured"));
            }

            var client = _httpClientFactory.CreateClient("PythonScraperManager");
            client.BaseAddress = new Uri(pythonServiceUrl);

            var response = await client.GetAsync("/api/v1/llm/tools");

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);
                return Ok(ApiResponse<JsonElement>.Ok(result));
            }
            else
            {
                return StatusCode((int)response.StatusCode, ApiResponse<JsonElement>.Fail("Failed to get tools", "UPSTREAM_ERROR"));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting tools");
            return StatusCode(500, ApiResponse<JsonElement>.InternalError("Internal server error"));
        }
    }

    [HttpGet("tools/config")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<JsonElement>>> GetToolsConfig()
    {
        try
        {
            var pythonServiceUrl = await GetPythonServiceUrlAsync();
            if (string.IsNullOrEmpty(pythonServiceUrl))
            {
                return StatusCode(503, ApiResponse<JsonElement>.ServiceUnavailable("Python service URL not configured"));
            }

            var client = _httpClientFactory.CreateClient("PythonScraperManager");
            client.BaseAddress = new Uri(pythonServiceUrl);

            var response = await client.GetAsync("/api/v1/llm/tools/config");

            if (response.IsSuccessStatusCode)
            {
                var responseContent = await response.Content.ReadAsStringAsync();
                var result = JsonSerializer.Deserialize<JsonElement>(responseContent);
                return Ok(ApiResponse<JsonElement>.Ok(result));
            }
            else
            {
                return StatusCode((int)response.StatusCode, ApiResponse<JsonElement>.Fail("Failed to get tools config", "UPSTREAM_ERROR"));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting tools config");
            return StatusCode(500, ApiResponse<JsonElement>.InternalError("Internal server error"));
        }
    }

    private async Task<string> GetPythonServiceUrlAsync()
    {
        try
        {
            var scraperServiceConfig = await _configProvider.GetScraperServiceConfigurationAsync();
            if (scraperServiceConfig != null && !string.IsNullOrEmpty(scraperServiceConfig.PythonServiceUrl))
            {
                return scraperServiceConfig.PythonServiceUrl;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get Python service URL from database, using fallback");
        }

        // Fallback to configuration
        return _configuration["ScraperService:PythonServiceUrl"] ?? "http://python-scraper:8001";
    }
}

public class GenerateWithToolsRequest
{
    public string Prompt { get; set; } = "";
    public string? ServerName { get; set; }
    public string? Model { get; set; }
    public int? MaxIterations { get; set; }
    public List<string>? EnabledTools { get; set; }
}
