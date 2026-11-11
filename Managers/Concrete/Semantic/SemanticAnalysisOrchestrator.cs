using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Services.Integration;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticAnalysisOrchestrator : ISemanticAnalysisOrchestrator
{
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ISemanticPoller _poller;
    private readonly ILogger<SemanticAnalysisOrchestrator> _logger;

    // Tracks which analysis types are in-flight per scraperId. Used by the
    // legacy "are you still running?" probe — the value never escapes this
    // class today, but it must survive the partial-class kill so the next
    // wave can decide whether to keep or remove the probe.
    private readonly ConcurrentDictionary<int, List<string>> _runningAnalyses = new();

    public SemanticAnalysisOrchestrator(
        IPythonScraperHttpClient pythonClient,
        ISemanticPoller poller,
        ILogger<SemanticAnalysisOrchestrator> logger)
    {
        _pythonClient = pythonClient;
        _poller = poller;
        _logger = logger;
    }

    public async Task<TriggerSemanticAnalysisResponse> TriggerSemanticAnalysisAsync(TriggerSemanticAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Triggering semantic analysis for scraper {ScraperId} with types: {AnalysisTypes}",
                request.ScraperId, string.Join(", ", request.AnalysisTypes));

            var response = new TriggerSemanticAnalysisResponse
            {
                Success = true,
                Message = "Semantic analysis triggered successfully"
            };

            using var httpClient = _pythonClient.CreateClient();

            foreach (var analysisType in request.AnalysisTypes)
            {
                try
                {
                    var endpoint = SemanticPayloadHelpers.GetAnalysisEndpoint(analysisType);
                    var payload = SemanticPayloadHelpers.CreateAnalysisPayload(analysisType, request);

                    var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
                    var httpResponse = await httpClient.PostAsync(_pythonClient.BuildUrl($"{endpoint}"), jsonContent, cancellationToken);

                    if (httpResponse.IsSuccessStatusCode)
                    {
                        response.TriggeredAnalyses.Add(analysisType);
                        _logger.LogInformation("Successfully triggered {AnalysisType} analysis", analysisType);
                    }
                    else
                    {
                        response.FailedAnalyses.Add(analysisType);
                        _logger.LogWarning("Failed to trigger {AnalysisType} analysis: {StatusCode}",
                            analysisType, httpResponse.StatusCode);
                    }
                }
                catch (Exception ex)
                {
                    response.FailedAnalyses.Add(analysisType);
                    _logger.LogError(ex, "Error triggering {AnalysisType} analysis", analysisType);
                }
            }

            response.Success = response.TriggeredAnalyses.Count > 0;
            if (!response.Success)
            {
                response.Message = "Failed to trigger any analysis types";
            }

            if (response.TriggeredAnalyses.Count > 0)
            {
                _runningAnalyses[request.ScraperId] = response.TriggeredAnalyses.ToList();
            }

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in TriggerSemanticAnalysisAsync");
            return new TriggerSemanticAnalysisResponse
            {
                Success = false,
                Message = $"Error triggering semantic analysis: {ex.Message}"
            };
        }
    }

    public async Task<SemanticAnalysisResultDto?> RunComprehensiveSemanticAnalysisAsync(
        int scraperRunId,
        int scraperId,
        List<Dictionary<string, object>> contentItems,
        Dictionary<string, object>? configuration = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Running comprehensive semantic analysis for scraper run {RunId}", scraperRunId);

            var waitForCompletion = false;
            if (configuration != null && configuration.TryGetValue("WaitForCompletion", out var waitObj))
            {
                waitForCompletion = waitObj is bool waitBool ? waitBool : bool.TryParse(waitObj?.ToString(), out var parsed) && parsed;
            }

            var request = new TriggerSemanticAnalysisRequest
            {
                ScraperId = scraperId,
                ScraperRunId = scraperRunId,
                AnalysisTypes = new List<string> { "comprehensive-analysis" },
                WaitForCompletion = waitForCompletion,
                Parameters = new TriggerSemanticAnalysisParameters
                {
                    ContentItems = contentItems.Select(item => new ContentItemData
                    {
                        Id = item.GetValueOrDefault("id", "")?.ToString() ?? "",
                        Title = item.GetValueOrDefault("title", "")?.ToString() ?? "",
                        Content = item.GetValueOrDefault("content", "")?.ToString() ?? "",
                        Url = item.GetValueOrDefault("url", "")?.ToString() ?? "",
                        Metadata = item.ToDictionary(kvp => kvp.Key, kvp => kvp.Value?.ToString() ?? ""),
                        CreatedAt = DateTime.TryParse(item.GetValueOrDefault("created_at", "")?.ToString(), out var created) ? created : DateTime.UtcNow
                    }).ToList()
                }
            };

            var response = await TriggerSemanticAnalysisAsync(request, cancellationToken);

            if (response.Success && response.TriggeredAnalyses.Count > 0)
            {
                if (request.WaitForCompletion)
                {
                    var analysisResult = await _poller.PollForAnalysisResultsAsync(request.ScraperId, response.TriggeredAnalyses, TimeSpan.FromMinutes(5));
                    if (analysisResult != null)
                    {
                        return new SemanticAnalysisResultDto
                        {
                            Id = analysisResult.Id,
                            ScraperRunId = analysisResult.ScraperRunId,
                            ScraperId = analysisResult.ScraperId,
                            AnalysisId = analysisResult.AnalysisId,
                            AnalysisType = analysisResult.AnalysisType.ToString(),
                            ConfidenceScore = analysisResult.ConfidenceScore,
                            ProcessingTimeMs = analysisResult.ProcessingTimeMs,
                            ComponentsUsed = string.IsNullOrEmpty(analysisResult.ComponentsUsed) ? Array.Empty<string>() : analysisResult.ComponentsUsed.Split(',', StringSplitOptions.RemoveEmptyEntries),
                            InsightsSummary = analysisResult.InsightsSummary,
                            Success = analysisResult.Success,
                            ErrorMessage = analysisResult.ErrorMessage,
                            CreatedAt = analysisResult.CreatedAt
                        };
                    }
                    return null;
                }
                return null; // Results will come via callback
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running comprehensive semantic analysis");
            return null;
        }
    }

    public async Task<SemanticClusterDto?> RunSemanticClusteringAsync(
        int scraperRunId,
        int scraperId,
        List<Dictionary<string, object>> contentItems,
        Dictionary<string, object>? configuration = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                run_id = scraperRunId,
                scraper_id = scraperId,
                content_items = contentItems,
                config = configuration ?? new Dictionary<string, object>()
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/cluster-content"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully triggered semantic clustering for run {RunId}", scraperRunId);
                return null; // Results will come via callback
            }
            else
            {
                _logger.LogWarning("Failed to trigger semantic clustering: {StatusCode}", response.StatusCode);
                return null;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running semantic clustering");
            return null;
        }
    }

    public async Task<bool> TriggerBoatClusteringAsync(
        int scraperRunId,
        int scraperId,
        List<Dictionary<string, object>> boatListings,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                scraped_boats = boatListings,
                run_id = scraperRunId,
                scraper_id = scraperId
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/cluster-boats"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully triggered boat clustering for {Count} boats (run {RunId})",
                    boatListings.Count, scraperRunId);
                return true;
            }
            else
            {
                var responseContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to trigger boat clustering: {StatusCode} - {Content}",
                    response.StatusCode, responseContent);
                return false;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error triggering boat clustering for run {RunId}", scraperRunId);
            return false;
        }
    }

    public async Task<MarketIntelligenceResultDto?> RunMarketIntelligenceAnalysisAsync(
        int scraperRunId,
        int scraperId,
        List<Dictionary<string, object>> marketData,
        string analysisScope = "comprehensive",
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                run_id = scraperRunId,
                scraper_id = scraperId,
                market_data = marketData,
                analysis_scope = analysisScope
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/analyze-market"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully triggered market intelligence analysis for run {RunId}", scraperRunId);
                return new MarketIntelligenceResultDto
                {
                    ScraperRunId = scraperRunId,
                    ScraperId = scraperId,
                    AnalysisId = $"market-{scraperRunId}-{DateTime.UtcNow.Ticks}",
                    AnalysisScope = analysisScope,
                    Success = true,
                    MarketOverview = "Analysis triggered successfully. Results will arrive via callback.",
                    CreatedAt = DateTime.UtcNow
                };
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to trigger market intelligence analysis: {StatusCode} - {Content}", response.StatusCode, errorContent);
                return new MarketIntelligenceResultDto
                {
                    ScraperRunId = scraperRunId,
                    ScraperId = scraperId,
                    Success = false,
                    ErrorMessage = $"Failed to trigger analysis: HTTP {(int)response.StatusCode}",
                    CreatedAt = DateTime.UtcNow
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error running market intelligence analysis");
            return new MarketIntelligenceResultDto
            {
                ScraperRunId = scraperRunId,
                ScraperId = scraperId,
                Success = false,
                ErrorMessage = $"Error triggering analysis: {ex.Message}",
                CreatedAt = DateTime.UtcNow
            };
        }
    }

    public async Task<SemanticRecommendationResultDto?> GenerateSemanticRecommendationsAsync(
        int scraperRunId,
        int scraperId,
        Dictionary<string, object> userPreferences,
        string recommendationType = "personalized",
        string context = "buyer",
        int maxRecommendations = 10,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                run_id = scraperRunId,
                scraper_id = scraperId,
                user_preferences = userPreferences,
                recommendation_type = recommendationType,
                context,
                max_recommendations = maxRecommendations
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/generate-recommendations"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("Successfully triggered recommendation generation for run {RunId}", scraperRunId);
                return new SemanticRecommendationResultDto
                {
                    ScraperRunId = scraperRunId,
                    ScraperId = scraperId,
                    AnalysisId = $"rec-{scraperRunId}-{DateTime.UtcNow.Ticks}",
                    RecommendationType = recommendationType,
                    RecommendationContext = context,
                    Success = true,
                    Explanation = "Recommendation generation triggered successfully. Results will arrive via callback.",
                    CreatedAt = DateTime.UtcNow
                };
            }
            else
            {
                var errorContent = await response.Content.ReadAsStringAsync(cancellationToken);
                _logger.LogWarning("Failed to trigger recommendation generation: {StatusCode} - {Content}", response.StatusCode, errorContent);
                return new SemanticRecommendationResultDto
                {
                    ScraperRunId = scraperRunId,
                    ScraperId = scraperId,
                    RecommendationType = recommendationType,
                    Success = false,
                    ErrorMessage = $"Failed to trigger recommendations: HTTP {(int)response.StatusCode}",
                    CreatedAt = DateTime.UtcNow
                };
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating semantic recommendations");
            return new SemanticRecommendationResultDto
            {
                ScraperRunId = scraperRunId,
                ScraperId = scraperId,
                RecommendationType = recommendationType,
                Success = false,
                ErrorMessage = $"Error triggering recommendations: {ex.Message}",
                CreatedAt = DateTime.UtcNow
            };
        }
    }
}
