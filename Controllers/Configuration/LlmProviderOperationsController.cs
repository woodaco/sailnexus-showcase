using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Infrastructure;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;

namespace SailNexus.Controllers.Configuration;

/// <summary>
/// Per-provider runtime operations: set-default, live connectivity test,
/// available-models discovery, and per-provider model CRUD (upsert /
/// delete). Shares the <c>/api/llmprovider</c> prefix with the sibling
/// <see cref="LlmProviderController"/> (registration CRUD) and
/// <see cref="LlmProviderPythonController"/> (Python bootstrap) so every
/// URL is preserved byte-for-byte across the T-0687 partial-class split.
/// </summary>
[ApiController]
[Route("api/llmprovider")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class LlmProviderOperationsController : ApiControllerBase
{
    private readonly ILlmProviderManager _llmProviders;
    private readonly IConfiguration _configuration;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<LlmProviderOperationsController> _logger;

    public LlmProviderOperationsController(
        ILlmProviderManager llmProviders,
        IConfiguration configuration,
        IHttpClientFactory httpClientFactory,
        ILogger<LlmProviderOperationsController> logger)
    {
        _llmProviders = llmProviders;
        _configuration = configuration;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    [HttpPost("{id:int}/set-default")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderDto>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderDto>>> SetDefaultProvider(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _llmProviders.SetDefaultLlmProviderAsync(id, cancellationToken);
            _logger.LogInformation("Set LLM provider as default: {Name}", provider.Name);
            return Ok(ApiResponse<LlmProviderDto>.Ok(LlmProviderMapping.MapToDto(provider, _configuration)));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<LlmProviderDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting default LLM provider {Id}", id);
            return StatusCode(500, ApiResponse<LlmProviderDto>.InternalError("Failed to set default LLM provider"));
        }
    }

    [HttpPost("{id:int}/test")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderTestResult>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderTestResult>>> TestConnection(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _llmProviders.GetLlmProviderAsync(id, cancellationToken);
            if (provider == null)
            {
                return NotFound(ApiResponse<LlmProviderTestResult>.NotFound($"LLM provider with ID {id} not found"));
            }

            var result = await TestProviderConnectionAsync(provider, cancellationToken);
            return Ok(ApiResponse<LlmProviderTestResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing LLM provider connection {Id}", id);
            return StatusCode(500, ApiResponse<LlmProviderTestResult>.InternalError("Failed to test provider connection"));
        }
    }

    [HttpGet("{id:int}/models/available")]
    [ProducesResponseType(typeof(ApiResponse<List<string>>), 200)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetAvailableModels(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var provider = await _llmProviders.GetLlmProviderAsync(id, cancellationToken);
            if (provider == null)
            {
                return NotFound(ApiResponse<List<string>>.NotFound($"LLM provider with ID {id} not found"));
            }

            var models = await FetchAvailableModelsAsync(provider, cancellationToken);
            return Ok(ApiResponse<List<string>>.Ok(models));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching available models for provider {Id}", id);
            return StatusCode(500, ApiResponse<List<string>>.InternalError("Failed to fetch available models"));
        }
    }

    [HttpPost("{id:int}/models")]
    [ProducesResponseType(typeof(ApiResponse<LlmProviderModelDto>), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<LlmProviderModelDto>>> UpsertModel(int id, [FromBody] UpsertLlmProviderModelRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var model = await _llmProviders.UpsertLlmProviderModelAsync(id, request, cancellationToken);
            return Ok(ApiResponse<LlmProviderModelDto>.Ok(LlmProviderMapping.MapModelToDto(model)));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<LlmProviderModelDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error upserting model for provider {Id}", id);
            return StatusCode(500, ApiResponse<LlmProviderModelDto>.InternalError("Failed to upsert model"));
        }
    }

    [HttpDelete("{id:int}/models/{modelId:int}")]
    [ProducesResponseType(204)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<IActionResult> DeleteModel(int id, int modelId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _llmProviders.DeleteLlmProviderModelAsync(id, modelId, cancellationToken);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting model {ModelId} from provider {Id}", modelId, id);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to delete model"));
        }
    }

    // ----------------------------------------------------------------
    // Live connectivity testing — provider-type-specific HTTP probes
    // ----------------------------------------------------------------

    private async Task<LlmProviderTestResult> TestProviderConnectionAsync(LlmProvider provider, CancellationToken cancellationToken)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            using var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            // Read API key from configuration
            var configKey = LlmProviderMapping.GetApiKeyConfigKey(provider);
            var apiKey = !string.IsNullOrEmpty(configKey) ? _configuration[configKey] : null;

            switch (provider.ProviderType)
            {
                case LlmProviderType.Local:
                    return await TestLocalLlmConnection(client, provider, stopwatch, cancellationToken);

                case LlmProviderType.OpenAI:
                case LlmProviderType.OpenAICompatible:
                    return await TestOpenAIConnection(client, provider, apiKey, stopwatch, cancellationToken);

                case LlmProviderType.Anthropic:
                    return await TestAnthropicConnection(client, provider, apiKey, stopwatch, cancellationToken);

                case LlmProviderType.AzureOpenAI:
                    return await TestAzureOpenAIConnection(client, provider, apiKey, stopwatch, cancellationToken);

                default:
                    return new LlmProviderTestResult
                    {
                        Success = false,
                        Error = $"Unknown provider type: {provider.ProviderType}"
                    };
            }
        }
        catch (TaskCanceledException)
        {
            stopwatch.Stop();
            return new LlmProviderTestResult
            {
                Success = false,
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
                Error = "Connection timed out"
            };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new LlmProviderTestResult
            {
                Success = false,
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
                Error = ex.Message,
                ErrorDetails = ex.ToString()
            };
        }
    }

    private async Task<LlmProviderTestResult> TestLocalLlmConnection(HttpClient client, LlmProvider provider, System.Diagnostics.Stopwatch stopwatch, CancellationToken cancellationToken)
    {
        var baseUrl = provider.BaseUrl?.TrimEnd('/') ?? LlmDefaults.LocalLlmUrl;
        var response = await client.GetAsync($"{baseUrl}/v1/models", cancellationToken);
        stopwatch.Stop();

        if (response.IsSuccessStatusCode)
        {
            // Also try to get models
            var models = await FetchLocalModels(client, baseUrl, cancellationToken);
            return new LlmProviderTestResult
            {
                Success = true,
                Message = "Connected to local LLM server",
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
                AvailableModels = models
            };
        }

        return new LlmProviderTestResult
        {
            Success = false,
            ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
            Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}"
        };
    }

    private async Task<LlmProviderTestResult> TestOpenAIConnection(HttpClient client, LlmProvider provider, string? apiKey, System.Diagnostics.Stopwatch stopwatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(apiKey))
        {
            return new LlmProviderTestResult { Success = false, Error = "API key is required for OpenAI" };
        }

        var baseUrl = provider.BaseUrl?.TrimEnd('/') ?? "https://api.openai.com/v1";
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

        if (!string.IsNullOrEmpty(provider.OrganizationId))
        {
            client.DefaultRequestHeaders.Add("OpenAI-Organization", provider.OrganizationId);
        }

        var response = await client.GetAsync($"{baseUrl}/models", cancellationToken);
        stopwatch.Stop();

        if (response.IsSuccessStatusCode)
        {
            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var models = ParseOpenAIModelsResponse(json);
            return new LlmProviderTestResult
            {
                Success = true,
                Message = "Connected to OpenAI API",
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
                AvailableModels = models
            };
        }

        var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
        return new LlmProviderTestResult
        {
            Success = false,
            ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
            Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}",
            ErrorDetails = errorContent
        };
    }

    private async Task<LlmProviderTestResult> TestAnthropicConnection(HttpClient client, LlmProvider provider, string? apiKey, System.Diagnostics.Stopwatch stopwatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(apiKey))
        {
            return new LlmProviderTestResult { Success = false, Error = "API key is required for Anthropic" };
        }

        // Anthropic doesn't have a models endpoint, so we test with a minimal completion
        var baseUrl = provider.BaseUrl?.TrimEnd('/') ?? "https://api.anthropic.com";
        client.DefaultRequestHeaders.Add("x-api-key", apiKey);
        client.DefaultRequestHeaders.Add("anthropic-version", "2023-06-01");

        // Make a minimal request to verify credentials
        var modelId = !string.IsNullOrWhiteSpace(provider.DefaultModelId)
            ? provider.DefaultModelId
            : "claude-sonnet-4-6";
        var request = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v1/messages");
        request.Content = new StringContent(
            System.Text.Json.JsonSerializer.Serialize(new
            {
                model = modelId,
                max_tokens = 1,
                messages = new[] { new { role = "user", content = "Hi" } }
            }),
            Encoding.UTF8,
            "application/json");

        var response = await client.SendAsync(request, cancellationToken);
        stopwatch.Stop();

        if (response.IsSuccessStatusCode)
        {
            return new LlmProviderTestResult
            {
                Success = true,
                Message = "Connected to Anthropic API",
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
                AvailableModels = new List<string>
                {
                    "claude-opus-4-7",
                    "claude-sonnet-4-6",
                    "claude-haiku-4-5-20251001"
                }
            };
        }

        var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
        // Parse Anthropic error message for a user-friendly display
        var errorMessage = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}";
        try
        {
            var errorJson = System.Text.Json.JsonDocument.Parse(errorContent);
            if (errorJson.RootElement.TryGetProperty("error", out var errorObj) &&
                errorObj.TryGetProperty("message", out var msg))
            {
                errorMessage = $"Anthropic API: {msg.GetString()}";
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to parse Anthropic error body; falling back to status code message");
        }

        return new LlmProviderTestResult
        {
            Success = false,
            ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
            Error = errorMessage,
            ErrorDetails = errorContent
        };
    }

    private async Task<LlmProviderTestResult> TestAzureOpenAIConnection(HttpClient client, LlmProvider provider, string? apiKey, System.Diagnostics.Stopwatch stopwatch, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(apiKey))
        {
            return new LlmProviderTestResult { Success = false, Error = "API key is required for Azure OpenAI" };
        }

        if (string.IsNullOrEmpty(provider.BaseUrl))
        {
            return new LlmProviderTestResult { Success = false, Error = "Base URL (Azure endpoint) is required" };
        }

        var apiVersion = provider.AzureApiVersion ?? "2024-02-01";
        client.DefaultRequestHeaders.Add("api-key", apiKey);

        var response = await client.GetAsync($"{provider.BaseUrl.TrimEnd('/')}/openai/deployments?api-version={apiVersion}", cancellationToken);
        stopwatch.Stop();

        if (response.IsSuccessStatusCode)
        {
            return new LlmProviderTestResult
            {
                Success = true,
                Message = "Connected to Azure OpenAI",
                ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds
            };
        }

        var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
        return new LlmProviderTestResult
        {
            Success = false,
            ResponseTimeMs = stopwatch.Elapsed.TotalMilliseconds,
            Error = $"HTTP {(int)response.StatusCode}: {response.ReasonPhrase}",
            ErrorDetails = errorContent
        };
    }

    // ----------------------------------------------------------------
    // Available-models discovery — provider-type-specific fetch
    // ----------------------------------------------------------------

    private async Task<List<string>> FetchAvailableModelsAsync(LlmProvider provider, CancellationToken cancellationToken)
    {
        using var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(30);

        // Read API key from configuration
        var configKey = LlmProviderMapping.GetApiKeyConfigKey(provider);
        var apiKey = !string.IsNullOrEmpty(configKey) ? _configuration[configKey] : null;

        switch (provider.ProviderType)
        {
            case LlmProviderType.Local:
                var baseUrl = provider.BaseUrl?.TrimEnd('/') ?? LlmDefaults.LocalLlmUrl;
                return await FetchLocalModels(client, baseUrl, cancellationToken);

            case LlmProviderType.OpenAI:
            case LlmProviderType.OpenAICompatible:
                return await FetchOpenAIModels(client, provider, apiKey, cancellationToken);

            case LlmProviderType.Anthropic:
                // Anthropic doesn't have a models endpoint
                return new List<string>
                {
                    "claude-opus-4-7",
                    "claude-sonnet-4-6",
                    "claude-haiku-4-5-20251001"
                };

            case LlmProviderType.AzureOpenAI:
                // Azure requires specific deployment names
                return new List<string> { provider.AzureDeploymentName ?? "gpt-4" };

            default:
                return new List<string>();
        }
    }

    private async Task<List<string>> FetchLocalModels(HttpClient client, string baseUrl, CancellationToken cancellationToken)
    {
        try
        {
            var response = await client.GetAsync($"{baseUrl}/v1/models", cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("data", out var data))
                {
                    return data.EnumerateArray()
                        .Select(m => m.GetProperty("id").GetString() ?? "")
                        .Where(id => !string.IsNullOrEmpty(id))
                        .OrderBy(id => id)
                        .ToList();
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch local LLM models");
        }

        return new List<string>();
    }

    private async Task<List<string>> FetchOpenAIModels(HttpClient client, LlmProvider provider, string? apiKey, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(apiKey)) return new List<string>();

        var baseUrl = provider.BaseUrl?.TrimEnd('/') ?? "https://api.openai.com/v1";
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

        try
        {
            var response = await client.GetAsync($"{baseUrl}/models", cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadAsStringAsync(cancellationToken);
                return ParseOpenAIModelsResponse(json);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch OpenAI models");
        }

        return new List<string>();
    }

    private static List<string> ParseOpenAIModelsResponse(string json)
    {
        var models = new List<string>();
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                models = data.EnumerateArray()
                    .Select(m => m.GetProperty("id").GetString() ?? "")
                    .Where(id => !string.IsNullOrEmpty(id))
                    .Where(id => id.StartsWith("gpt-") || id.StartsWith("text-embedding-") ||
                                 id.StartsWith("o1-") || id.StartsWith("o3-") || id.StartsWith("o4-") ||
                                 id.StartsWith("chatgpt-") || id.StartsWith("dall-e-") ||
                                 id.StartsWith("tts-") || id.StartsWith("whisper-"))
                    .OrderBy(id => id)
                    .ToList();
            }
        }
        catch
        {
            // Ignore parse errors
        }

        return models;
    }
}
