using System.Text.Json;

namespace SailNexus.Services.Configuration;

public sealed class LlmEmbeddingDimensionDetector : ILlmEmbeddingDimensionDetector
{
    private const int EmbeddingProbeTimeoutSeconds = 30;
    private const string JsonContentType = "application/json";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<LlmEmbeddingDimensionDetector> _logger;

    public LlmEmbeddingDimensionDetector(
        IHttpClientFactory httpClientFactory,
        ILogger<LlmEmbeddingDimensionDetector> logger)
    {
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task<int?> DetectEmbeddingDimensionAsync(string serverUrl, string modelName, CancellationToken ct = default)
    {
        var client = _httpClientFactory.CreateClient();
        client.Timeout = TimeSpan.FromSeconds(EmbeddingProbeTimeoutSeconds);
        var baseUrl = serverUrl.TrimEnd('/');

        _logger.LogDebug("Detecting embedding dimension for {Model} on {Server}", modelName, serverUrl);

        // Try Ollama format first
        var dimension = await TryDetectDimensionViaOllamaAsync(client, baseUrl, modelName, ct);
        if (dimension.HasValue)
            return dimension;

        // Try OpenAI-compatible format
        dimension = await TryDetectDimensionViaOpenAIAsync(client, baseUrl, modelName, ct);
        return dimension;
    }

    private async Task<int?> TryDetectDimensionViaOllamaAsync(
        HttpClient client, string baseUrl, string modelName, CancellationToken ct)
    {
        try
        {
            var requestBody = new { model = modelName, prompt = "test" };
            var jsonContent = new StringContent(
                JsonSerializer.Serialize(requestBody),
                System.Text.Encoding.UTF8,
                JsonContentType);

            var response = await client.PostAsync($"{baseUrl}/api/embeddings", jsonContent, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(content);

            if (doc.RootElement.TryGetProperty("embedding", out var embeddingArray) &&
                embeddingArray.ValueKind == JsonValueKind.Array)
            {
                var dim = embeddingArray.GetArrayLength();
                _logger.LogInformation("Detected embedding dimension for {Model}: {Dimension} (via Ollama)", modelName, dim);
                return dim;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Ollama /api/embeddings not available for {Model}", modelName);
        }

        return null;
    }

    private async Task<int?> TryDetectDimensionViaOpenAIAsync(
        HttpClient client, string baseUrl, string modelName, CancellationToken ct)
    {
        try
        {
            var requestBody = new { model = modelName, input = "test" };
            var jsonContent = new StringContent(
                JsonSerializer.Serialize(requestBody),
                System.Text.Encoding.UTF8,
                JsonContentType);

            var response = await client.PostAsync($"{baseUrl}/v1/embeddings", jsonContent, ct);
            if (!response.IsSuccessStatusCode)
                return null;

            var content = await response.Content.ReadAsStringAsync(ct);
            using var doc = JsonDocument.Parse(content);

            if (doc.RootElement.TryGetProperty("data", out var dataArray) &&
                dataArray.ValueKind == JsonValueKind.Array &&
                dataArray.GetArrayLength() > 0)
            {
                var firstResult = dataArray[0];
                if (firstResult.TryGetProperty("embedding", out var embeddingArray) &&
                    embeddingArray.ValueKind == JsonValueKind.Array)
                {
                    var dim = embeddingArray.GetArrayLength();
                    _logger.LogInformation("Detected embedding dimension for {Model}: {Dimension} (via OpenAI-compatible)", modelName, dim);
                    return dim;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "OpenAI-compatible /v1/embeddings not available for {Model}", modelName);
        }

        return null;
    }
}
