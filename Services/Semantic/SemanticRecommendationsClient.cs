using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

public sealed class SemanticRecommendationsClient : ISemanticRecommendationsClient
{
    private readonly SemanticRecommendationClientHttp _http;
    private readonly ILogger<SemanticRecommendationsClient> _logger;

    public SemanticRecommendationsClient(
        SemanticRecommendationClientHttp http,
        ILogger<SemanticRecommendationsClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<PythonSemanticRecommendationsResponse> GetSemanticRecommendationsAsync(
        string userId,
        PythonSemanticRecommendationsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogWarning("Semantic service not ready for recommendations");
                return new PythonSemanticRecommendationsResponse
                {
                    Success = false,
                    ErrorMessage = "Semantic recommendation service is not available"
                };
            }

            var requestBody = new
            {
                user_id = userId,
                recommendation_type = request.RecommendationType,
                context = request.Context,
                max_recommendations = request.MaxRecommendations,
                preferences = request.Preferences != null ? SemanticRecommendationClientShared.MapPreferences(request.Preferences) : null,
                recently_viewed_boat_ids = request.RecentlyViewedBoatIds,
                favorited_boat_ids = request.FavoritedBoatIds
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.SemanticRecommendationsTimeoutSeconds;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/personalized-recommendations",
                content,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Semantic recommendations failed: {StatusCode} - {Error}",
                    response.StatusCode, errorContent);

                return new PythonSemanticRecommendationsResponse
                {
                    Success = false,
                    ErrorMessage = $"Service returned {response.StatusCode}: {errorContent}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<PythonSemanticRecommendationsResponse>(responseContent, SemanticRecommendationClientShared.JsonOptions);

            if (result != null)
            {
                result.Success = true;
                _logger.LogDebug("Got {Count} semantic recommendations for user {UserId}",
                    result.Recommendations.Count, userId);
            }

            return result ?? new PythonSemanticRecommendationsResponse { Success = false, ErrorMessage = "Failed to parse response" };
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Semantic recommendations request timed out for user {UserId}", userId);
            return new PythonSemanticRecommendationsResponse
            {
                Success = false,
                ErrorMessage = "Request timed out"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic recommendations for user {UserId}", userId);
            return new PythonSemanticRecommendationsResponse
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    public async Task<PythonSemanticRecommendationsResponse> GetTasteBasedRecommendationsAsync(
        string userId,
        List<int> favoriteBoatIds,
        int maxRecommendations = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                return new PythonSemanticRecommendationsResponse
                {
                    Success = false,
                    ErrorMessage = "Semantic service not available"
                };
            }

            var requestBody = new
            {
                user_id = userId,
                favorite_boat_ids = favoriteBoatIds,
                max_recommendations = maxRecommendations
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(config.SemanticRecommendationsTimeoutSeconds));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/user-taste-vector",
                content,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Taste-based recommendations failed: {StatusCode}", response.StatusCode);
                return new PythonSemanticRecommendationsResponse
                {
                    Success = false,
                    ErrorMessage = $"Service returned {response.StatusCode}: {errorContent}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(responseContent);

            var recommendations = new List<PythonRecommendationItem>();
            if (doc.RootElement.TryGetProperty("data", out var data) &&
                data.TryGetProperty("recommendations", out var recs))
            {
                foreach (var rec in recs.EnumerateArray())
                {
                    recommendations.Add(new PythonRecommendationItem
                    {
                        SimilarityScore = rec.TryGetProperty("similarity_score", out var ss) ? ss.GetDecimal() : 0,
                        BoatData = rec.TryGetProperty("listing_data", out var ld)
                            ? JsonSerializer.Deserialize<Dictionary<string, object>>(ld.GetRawText())
                            : null
                    });
                }
            }

            return new PythonSemanticRecommendationsResponse
            {
                Success = true,
                Recommendations = recommendations,
                Explanation = $"Based on {favoriteBoatIds.Count} favorited boats"
            };
        }
        catch (OperationCanceledException)
        {
            return new PythonSemanticRecommendationsResponse { Success = false, ErrorMessage = "Request timed out" };
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Taste-based recommendations failed: {Error}", ex.Message);
            return new PythonSemanticRecommendationsResponse { Success = false, ErrorMessage = ex.Message };
        }
    }

    public async Task<bool> TriggerCollaborativeFilteringRebuildAsync(
        int daysBack = 7,
        bool forceSync = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogWarning("Semantic service not ready - cannot trigger CF rebuild");
                return false;
            }

            var requestBody = new
            {
                days_back = daysBack,
                force_sync = forceSync
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(120));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/collaborative-filtering/rebuild",
                content,
                cts.Token);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation(
                    "Triggered CF matrix rebuild: daysBack={DaysBack}, forceSync={ForceSync}",
                    daysBack, forceSync);
                return true;
            }

            var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
            _logger.LogWarning(
                "CF rebuild request failed: {StatusCode} - {Error}",
                response.StatusCode, errorContent);
            return false;
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("CF rebuild request timed out");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering CF rebuild");
            return false;
        }
    }

    public async Task<CollaborativeFilteringStats?> GetCollaborativeFilteringStatsAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogDebug("Semantic service not ready - cannot get CF stats");
                return null;
            }

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(30));

            var response = await _http.HttpClient.GetAsync(
                "/api/v1/semantic/collaborative-filtering/stats",
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogDebug("CF stats request failed: {StatusCode}", response.StatusCode);
                return null;
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            using var doc = JsonDocument.Parse(responseContent);

            if (!doc.RootElement.TryGetProperty("success", out var successElement) || !successElement.GetBoolean())
            {
                return null;
            }

            if (!doc.RootElement.TryGetProperty("data", out var dataElement))
            {
                return null;
            }

            return new CollaborativeFilteringStats
            {
                TotalUsers = dataElement.TryGetProperty("total_users", out var tu) ? tu.GetInt32() : 0,
                TotalItems = dataElement.TryGetProperty("total_items", out var ti) ? ti.GetInt32() : 0,
                TotalInteractions = dataElement.TryGetProperty("total_interactions", out var tint) ? tint.GetInt32() : 0,
                ActiveUsers = dataElement.TryGetProperty("active_users", out var au) ? au.GetInt32() : 0,
                UsersWithRejections = dataElement.TryGetProperty("users_with_rejections", out var uwr) ? uwr.GetInt32() : 0,
                MatrixAvailable = dataElement.TryGetProperty("matrix_available", out var ma) && ma.GetBoolean(),
                MatrixLastBuilt = dataElement.TryGetProperty("matrix_last_built", out var mlb) && mlb.ValueKind != JsonValueKind.Null
                    ? DateTime.Parse(mlb.GetString()!) : null,
                LastSync = dataElement.TryGetProperty("last_sync", out var ls) && ls.ValueKind != JsonValueKind.Null
                    ? DateTime.Parse(ls.GetString()!) : null,
                SyncCount = dataElement.TryGetProperty("sync_count", out var sc) ? sc.GetInt32() : 0,
                MatrixShape = dataElement.TryGetProperty("matrix_shape", out var ms) && ms.ValueKind == JsonValueKind.Array
                    ? ms.EnumerateArray().Select(e => e.GetInt32()).ToArray() : null,
                MatrixNonZeroElements = dataElement.TryGetProperty("matrix_nnz", out var mnnz) ? mnnz.GetInt32() : null
            };
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Error getting CF stats: {Error}", ex.Message);
            return null;
        }
    }
}
