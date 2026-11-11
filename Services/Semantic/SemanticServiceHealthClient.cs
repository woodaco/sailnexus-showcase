using System.Text.Json;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

public sealed class SemanticServiceHealthClient : ISemanticServiceHealthClient
{
    private readonly SemanticRecommendationClientHttp _http;
    private readonly ILogger<SemanticServiceHealthClient> _logger;

    public SemanticServiceHealthClient(
        SemanticRecommendationClientHttp http,
        ILogger<SemanticServiceHealthClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public Task<bool> IsServiceReadyAsync() => _http.IsServiceReadyAsync();

    public async Task<PythonEmbeddingHealthResponse> GetEmbeddingHealthAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return new PythonEmbeddingHealthResponse
                {
                    Success = false,
                    ErrorMessage = "Semantic service not available"
                };
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(30));

            var response = await _http.HttpClient.GetAsync(
                "/api/v1/semantic/embedding-health",
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                return new PythonEmbeddingHealthResponse
                {
                    Success = false,
                    ErrorMessage = $"Service returned {response.StatusCode}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(responseContent);

            if (!doc.RootElement.TryGetProperty("data", out var data))
            {
                return new PythonEmbeddingHealthResponse { Success = false, ErrorMessage = "No data in response" };
            }

            var embeddingDimension = data.TryGetProperty("embedding_dimension", out var ed) ? ed.GetInt32() : 0;

            var collectionExists = false;
            var collectionDimensionMatch = false;
            var collectionPointCount = 0;
            var actualDimension = 0;

            if (data.TryGetProperty("collections", out var collections) &&
                collections.ValueKind == JsonValueKind.Object)
            {
                if (collections.TryGetProperty("sailboat_listings", out var primaryCollection) &&
                    primaryCollection.ValueKind == JsonValueKind.Object)
                {
                    collectionPointCount = primaryCollection.TryGetProperty("points_count", out var pc) ? pc.GetInt32() : 0;
                    actualDimension = primaryCollection.TryGetProperty("vector_size", out var vs) ? vs.GetInt32() : 0;
                    collectionExists = !primaryCollection.TryGetProperty("status", out var st) ||
                                       st.GetString() != "error";
                    collectionDimensionMatch = actualDimension > 0 && actualDimension == embeddingDimension;
                }
            }

            var healthy = collectionExists && collectionDimensionMatch;
            var healthStatus = healthy ? "Healthy" : (collectionExists ? "Dimension Mismatch" : "No Collection");

            if (data.TryGetProperty("health", out var healthData) &&
                healthData.ValueKind == JsonValueKind.Object)
            {
                if (healthData.TryGetProperty("status", out var hs))
                {
                    var hsStr = hs.GetString() ?? "";
                    healthy = hsStr.Equals("Healthy", StringComparison.OrdinalIgnoreCase);
                    if (!string.IsNullOrEmpty(hsStr)) healthStatus = hsStr;
                }
            }

            return new PythonEmbeddingHealthResponse
            {
                Success = true,
                Healthy = healthy,
                Status = healthStatus,
                Mode = data.TryGetProperty("mode", out var mode) ? mode.GetString() ?? "" : "",
                EmbeddingModel = data.TryGetProperty("embedding_model", out var em) ? em.GetString() ?? "" : "",
                EmbeddingDimension = embeddingDimension,
                CollectionExists = collectionExists,
                CollectionDimensionMatch = collectionDimensionMatch,
                CollectionPointCount = collectionPointCount,
                ExpectedDimension = embeddingDimension,
                ActualDimension = actualDimension
            };
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Embedding health check timed out after 30 seconds");
            return new PythonEmbeddingHealthResponse
            {
                Success = false,
                ErrorMessage = "Health check timed out. The vector database may be unreachable."
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Embedding health check failed: {Error}", ex.Message);
            return new PythonEmbeddingHealthResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<PythonReindexResponse> ReindexEmbeddingsAsync(
        string collectionName = "sailboat_listings",
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return new PythonReindexResponse
                {
                    Success = false,
                    ErrorMessage = "Semantic service not available"
                };
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(60));

            var response = await _http.HttpClient.PostAsync(
                $"/api/v1/semantic/reindex?collection_name={Uri.EscapeDataString(collectionName)}",
                null,
                cts.Token);

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Reindex request failed: {StatusCode} - {Error}",
                    response.StatusCode, responseContent);
                return new PythonReindexResponse
                {
                    Success = false,
                    ErrorMessage = $"Reindex failed: {response.StatusCode}"
                };
            }

            using var doc = JsonDocument.Parse(responseContent);
            var root = doc.RootElement;

            if (root.TryGetProperty("data", out var data))
            {
                return new PythonReindexResponse
                {
                    Success = true,
                    Action = data.TryGetProperty("action", out var action) ? action.GetString() ?? "" : "",
                    Message = data.TryGetProperty("message", out var msg) ? msg.GetString() ?? "" : "",
                    PointsLost = data.TryGetProperty("points_lost", out var pl) ? pl.GetInt32() : 0,
                    NewDimension = data.TryGetProperty("new_dimension", out var nd) ? nd.GetInt32() : 0,
                    Model = data.TryGetProperty("model", out var model) ? model.GetString() : null
                };
            }

            return new PythonReindexResponse { Success = true, Message = "Reindex completed" };
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Reindex request timed out");
            return new PythonReindexResponse
            {
                Success = false,
                ErrorMessage = "Reindex request timed out. The operation may still be running."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during reindex");
            return new PythonReindexResponse { Success = false, ErrorMessage = ex.Message };
        }
    }
}
