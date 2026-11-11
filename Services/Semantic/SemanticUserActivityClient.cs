using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

public sealed class SemanticUserActivityClient : ISemanticUserActivityClient
{
    private readonly SemanticRecommendationClientHttp _http;
    private readonly ILogger<SemanticUserActivityClient> _logger;

    public SemanticUserActivityClient(
        SemanticRecommendationClientHttp http,
        ILogger<SemanticUserActivityClient> logger)
    {
        _http = http;
        _logger = logger;
    }

    public async Task<bool> TrackUserInteractionAsync(
        string userId,
        string interactionType,
        Dictionary<string, object> interactionData,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogDebug("Semantic service not ready - skipping interaction tracking");
                return false;
            }

            var requestBody = new
            {
                user_id = userId,
                interaction_type = interactionType,
                interaction_data = interactionData,
                timestamp = DateTime.UtcNow.ToString("o")
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.SemanticTrackingTimeoutSeconds;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/track-interaction",
                content,
                cts.Token);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogDebug("Tracked {InteractionType} interaction for user {UserId}", interactionType, userId);
                return true;
            }

            _logger.LogWarning("Failed to track interaction: {StatusCode}", response.StatusCode);
            return false;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogDebug("HTTP error tracking interaction (non-critical): {Error}", ex.Message);
            return false;
        }
        catch (TaskCanceledException ex)
        {
            _logger.LogDebug("Timeout tracking interaction (non-critical): {Error}", ex.Message);
            return false;
        }
        catch (JsonException ex)
        {
            _logger.LogDebug("JSON error tracking interaction (non-critical): {Error}", ex.Message);
            return false;
        }
    }

    public async Task<PythonInvestmentAnalysis> AnalyzeInvestmentAsync(
        int boatId,
        string? userId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _http.IsServiceReadyAsync())
            {
                _logger.LogWarning("Semantic service not ready for investment analysis");
                return new PythonInvestmentAnalysis
                {
                    Success = false,
                    BoatId = boatId,
                    ErrorMessage = "Investment analysis service is not available"
                };
            }

            var requestBody = new
            {
                boat_id = boatId,
                user_id = userId,
                analysis_type = "investment"
            };

            var json = JsonSerializer.Serialize(requestBody, SemanticRecommendationClientShared.JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");

            var config = await _http.GetConfigAsync();
            var timeoutSeconds = config.SemanticInvestmentAnalysisTimeoutSeconds;

            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            var response = await _http.HttpClient.PostAsync(
                "/api/v1/semantic/analyze-investment",
                content,
                cts.Token);

            if (!response.IsSuccessStatusCode)
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Investment analysis failed: {StatusCode} - {Error}",
                    response.StatusCode, errorContent);

                return new PythonInvestmentAnalysis
                {
                    Success = false,
                    BoatId = boatId,
                    ErrorMessage = $"Service returned {response.StatusCode}"
                };
            }

            var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
            var result = JsonSerializer.Deserialize<PythonInvestmentAnalysis>(responseContent, SemanticRecommendationClientShared.JsonOptions);

            if (result != null)
            {
                result.Success = true;
                result.BoatId = boatId;
                _logger.LogDebug("Got investment analysis for boat {BoatId}: score={Score}", boatId, result.InvestmentScore);
            }

            return result ?? new PythonInvestmentAnalysis { Success = false, BoatId = boatId, ErrorMessage = "Failed to parse response" };
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Investment analysis timed out for boat {BoatId}", boatId);
            return new PythonInvestmentAnalysis
            {
                Success = false,
                BoatId = boatId,
                ErrorMessage = "Request timed out"
            };
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "HTTP error analyzing investment for boat {BoatId}", boatId);
            return new PythonInvestmentAnalysis
            {
                Success = false,
                BoatId = boatId,
                ErrorMessage = ex.Message
            };
        }
        catch (JsonException ex)
        {
            _logger.LogError(ex, "JSON parse error analyzing investment for boat {BoatId}", boatId);
            return new PythonInvestmentAnalysis
            {
                Success = false,
                BoatId = boatId,
                ErrorMessage = ex.Message
            };
        }
    }
}
