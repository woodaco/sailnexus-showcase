using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Llm;
using System.Text;
using System.Text.Json;

namespace SailNexus.Services.Integration;

/// <summary>
/// Implementation of <see cref="ILlmGenerationClient"/>. Replaces the
/// Generation slice of the old PythonLlmClient god partial. All shared
/// HTTP plumbing (HttpClient, auth header, readiness gate, config cache)
/// lives in <see cref="PythonLlmClientHttp"/>; JSON parsing helpers live
/// in <see cref="PythonLlmJsonHelpers"/>.
/// </summary>
public class LlmGenerationClient : ILlmGenerationClient
{
    private readonly PythonLlmClientHttp _http;
    private readonly ILogger<LlmGenerationClient> _logger;

    public LlmGenerationClient(
        PythonLlmClientHttp http,
        ILogger<LlmGenerationClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<LlmGenerationResult> GenerateTextAsync(
        string prompt,
        int maxTokens,
        float temperature,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsLlmServiceReadyAsync())
            {
                _logger.LogWarning("LLM service not ready - cannot generate text");
                return LlmGenerationResult.ServiceNotReady();
            }

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.TextGenerationTimeoutSeconds;

            var requestBody = new
            {
                prompt = prompt,
                max_tokens = maxTokens,
                temperature = temperature
            };

            var json = JsonSerializer.Serialize(requestBody);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var request = _http.CreateRequestWithAuth(
                HttpMethod.Post,
                "/api/v1/llm/generate-text",
                content,
                capability: LlmCapability.TextGeneration,
                priority: RequestPriority.Batch,
                deadlineMs: timeoutSeconds * 1000);

            // Link the caller's CT (e.g. hub disconnect, 30s hub timeout) with
            // our own deadline so whichever fires first cancels the HTTP call.
            // Before this was added, a cancelled hub task would leave the LLM
            // request running indefinitely — and the distributed semaphore
            // slot with it.
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
            var response = await _http.HttpClient.SendAsync(request, linkedCts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync();
                _logger.LogWarning("LLM request failed with status {StatusCode}: {ErrorContent}",
                    response.StatusCode, errorContent);
                return LlmGenerationResult.Fail($"HTTP {(int)response.StatusCode}: {errorContent}");
            }

            var responseBody = await response.Content.ReadAsStringAsync();
            var responseData = JsonSerializer.Deserialize<JsonElement>(responseBody);

            var text = responseData.GetProperty("text").GetString() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                _logger.LogDebug("LLM returned empty text response");
                return LlmGenerationResult.Fail("LLM returned empty response");
            }
            return LlmGenerationResult.Ok(text);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "LLM text generation failed: {Error}", ex.Message);
            return LlmGenerationResult.Fail(ex.Message);
        }
    }

    public async Task<BoatConditionAnalysis> AnalyzeBoatConditionFromImagesAsync(List<string> imageUrls, string description, CancellationToken cancellationToken = default)
    {
        if (!await _http.IsLlmServiceReadyAsync())
        {
            throw new InvalidOperationException("LLM service is not ready for boat condition analysis");
        }

        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.ConditionAnalysisTimeoutSeconds;

        var requestBody = new { image_urls = imageUrls, description };
        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = _http.CreateRequestWithAuth(
            HttpMethod.Post,
            "/api/v1/llm/analyze-boat-condition",
            content,
            capability: LlmCapability.Vision,
            priority: RequestPriority.Batch,
            deadlineMs: timeoutSeconds * 1000);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var response = await _http.HttpClient.SendAsync(request, cts.Token);
        var responseBody = await response.Content.ReadAsStringAsync(cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Boat condition analysis HTTP {(int)response.StatusCode}: {PythonLlmJsonHelpers.Truncate(responseBody, 400)}");
        }

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var result = JsonSerializer.Deserialize<BoatConditionAnalysis>(responseBody, options)
            ?? throw new InvalidOperationException("Boat condition analysis response was empty");

        ValidateConditionAnalysis(result);
        return result;
    }

    private static void ValidateConditionAnalysis(BoatConditionAnalysis a)
    {
        if (a.ConfidenceScore <= 0)
            throw new InvalidOperationException("Boat condition analysis returned ConfidenceScore <= 0");
        if (a.HullCondition is null || a.SailsRigging is null || a.EngineCondition is null
            || a.Electronics is null || a.Interior is null || a.Systems is null)
            throw new InvalidOperationException("Boat condition analysis missing required component sub-objects");
    }

    public async Task<MarketPredictionAnalysis> GenerateMarketPredictionAsync(string make, string model, int year, decimal price, CancellationToken cancellationToken = default)
    {
        if (!await _http.IsLlmServiceReadyAsync())
        {
            throw new InvalidOperationException("LLM service is not ready for market prediction");
        }

        var config = await _http.GetConfigAsync();
        var timeoutSeconds = config.MarketPredictionTimeoutSeconds;

        var requestBody = new { make, model, year, price };
        var json = JsonSerializer.Serialize(requestBody);
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        var request = _http.CreateRequestWithAuth(
            HttpMethod.Post,
            "/api/v1/llm/market-prediction",
            content,
            capability: LlmCapability.TextGeneration,
            priority: RequestPriority.Interactive,
            deadlineMs: timeoutSeconds * 1000);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        var response = await _http.HttpClient.SendAsync(request, cts.Token);
        var responseBody = await response.Content.ReadAsStringAsync(cts.Token);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Market prediction HTTP {(int)response.StatusCode}: {PythonLlmJsonHelpers.Truncate(responseBody, 400)}");
        }

        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var result = JsonSerializer.Deserialize<MarketPredictionAnalysis>(responseBody, options)
            ?? throw new InvalidOperationException("Market prediction response was empty");

        if (result.Confidence <= 0)
            throw new InvalidOperationException("Market prediction returned Confidence <= 0");
        if (result.CurrentMarketValue <= 0)
            throw new InvalidOperationException("Market prediction returned CurrentMarketValue <= 0");

        return result;
    }
}
