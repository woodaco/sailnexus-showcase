using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Llm;
using SailNexus.DTOs.Semantic;
using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Integration;

/// <summary>
/// Implementation of <see cref="ILlmSearchAndExtractClient"/>. Replaces
/// the SearchAndExtract slice of the old PythonLlmClient god partial.
/// </summary>
public class LlmSearchAndExtractClient : ILlmSearchAndExtractClient
{
    private readonly PythonLlmClientHttp _http;
    private readonly ILogger<LlmSearchAndExtractClient> _logger;

    public LlmSearchAndExtractClient(
        PythonLlmClientHttp http,
        ILogger<LlmSearchAndExtractClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<NaturalLanguageSearchResult> ProcessNaturalLanguageSearchAsync(string query, int userId)
    {
        try
        {
            // Check if LLM service is ready before making the call
            if (!await _http.IsLlmServiceReadyAsync())
            {
                _logger.LogWarning("LLM service not ready, returning fallback search result");
                return new NaturalLanguageSearchResult { OriginalQuery = query, Confidence = 0, IsEstimated = true };
            }

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.NaturalLanguageSearchTimeoutSeconds;

            var requestBody = new
            {
                query = query,
                user_id = userId
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var request = _http.CreateRequestWithAuth(
                HttpMethod.Post,
                "/api/v1/llm/natural-language-search",
                content,
                capability: LlmCapability.TextGeneration,
                priority: RequestPriority.Interactive,
                deadlineMs: timeoutSeconds * 1000);

            // Use configurable timeout for LLM operations
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Natural language search request failed with {StatusCode}", response.StatusCode);
                return new NaturalLanguageSearchResult { OriginalQuery = query, Confidence = 0, IsEstimated = true };
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            };

            var result = JsonSerializer.Deserialize<JsonElement>(responseBody, options);

            return new NaturalLanguageSearchResult
            {
                OriginalQuery = query,
                ExtractedFilters = new ExtractedSearchFilters(), // This would need to be parsed from the result
                Confidence = (int)(result.TryGetProperty("interpretation_confidence", out var conf) ? conf.GetDouble() * 100 : 50)
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to process natural language search: {Error}", ex.Message);
            return new NaturalLanguageSearchResult { OriginalQuery = query, Confidence = 0, IsEstimated = true };
        }
    }

    public async Task<string> ExtractDataAsync(string html, string extractionTemplate)
    {
        try
        {
            // Check if LLM service is ready before making the call
            if (!await _http.IsLlmServiceReadyAsync())
            {
                _logger.LogDebug("LLM service not ready yet, returning empty extraction");
                return "{}";
            }

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.DataExtractionTimeoutSeconds;

            var requestBody = new
            {
                html = html,
                extractionTemplate = extractionTemplate
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var request = _http.CreateRequestWithAuth(
                HttpMethod.Post,
                "/api/v1/llm/extract-data",
                content,
                capability: LlmCapability.TextGeneration,
                priority: RequestPriority.Batch,
                deadlineMs: timeoutSeconds * 1000);

            // Use configurable timeout for LLM operations
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var response = await _http.HttpClient.SendAsync(request, cts.Token);
            if (!response.IsSuccessStatusCode)
                return "{}";

            var responseBody = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<JsonElement>(responseBody);

            if (result.TryGetProperty("extracted_data", out var data))
            {
                return data.GetString() ?? "{}";
            }

            return "{}";
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to extract data: {Error}", ex.Message);
            return "{}";
        }
    }

    /// <summary>
    /// Research a boat using tool-calling with full control over parameters.
    /// DebuggerNonUserCode prevents VS from breaking on timeout exceptions.
    /// </summary>
    [DebuggerNonUserCode]
    public async Task<BoatResearchResponse> ResearchBoatAsync(BoatResearchRequest request)
    {
        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.BoatResearchTimeoutSeconds;

        try
        {
            // Check if LLM service is ready before making the call
            if (!await _http.IsLlmServiceReadyAsync())
            {
                _logger.LogDebug("⏳ LLM service not ready - skipping boat research");
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = "LLM service not ready"
                };
            }

            if (string.IsNullOrWhiteSpace(request.BoatMake) || string.IsNullOrWhiteSpace(request.BoatModel))
            {
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = "BoatMake and BoatModel are required"
                };
            }

            _logger.LogInformation(
                "🔬 Starting tool-calling research for {Make} {Model} (year: {Year}, question: {Question})",
                request.BoatMake, request.BoatModel,
                request.Year?.ToString() ?? "any",
                request.ResearchQuestion ?? "general history");

            // Serialize request using the DTO with correct JsonPropertyName attributes
            var json = JsonSerializer.Serialize(request);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var httpRequest = _http.CreateRequestWithAuth(
                HttpMethod.Post,
                "/api/v1/llm/research-boat",
                content,
                capability: LlmCapability.ToolCalling,
                priority: RequestPriority.Batch,
                deadlineMs: timeoutSeconds * 1000);

            // Use long timeout for tool-calling operations
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            var response = await _http.HttpClient.SendAsync(httpRequest, cts.Token);

            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
            {
                _logger.LogWarning("Rate limited on boat research for {Make} {Model}", request.BoatMake, request.BoatModel);
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = "Rate limited"
                };
            }

            // Handle 503 Service Unavailable gracefully
            if (response.StatusCode == System.Net.HttpStatusCode.ServiceUnavailable)
            {
                _logger.LogWarning("⏳ LLM service unavailable (503) for boat research - Python service may be restarting");
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = "Service unavailable"
                };
            }

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("Boat research request failed with status {StatusCode}: {ErrorContent}",
                    response.StatusCode, errorContent);
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = $"HTTP {(int)response.StatusCode}: {errorContent}"
                };
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var result = JsonSerializer.Deserialize<BoatResearchResponse>(responseBody,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            if (result == null)
            {
                return new BoatResearchResponse
                {
                    Success = false,
                    Error = "Failed to deserialize response"
                };
            }

            _logger.LogInformation(
                "✅ Research completed for {Make} {Model}: {SourceCount} sources, {Iterations} iterations, {Tokens} tokens",
                request.BoatMake, request.BoatModel,
                result.SourcesSearched.Count, result.Iterations, result.TotalTokens);

            return result;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("⏱️ Boat research timed out after {TimeoutSeconds}s for {Make} {Model}",
                timeoutSeconds, request.BoatMake, request.BoatModel);
            return new BoatResearchResponse
            {
                Success = false,
                Error = $"Timeout after {timeoutSeconds} seconds"
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Boat research failed for {Make} {Model}: {Error}",
                request.BoatMake, request.BoatModel, ex.Message);
            return new BoatResearchResponse
            {
                Success = false,
                Error = ex.Message
            };
        }
    }
}
