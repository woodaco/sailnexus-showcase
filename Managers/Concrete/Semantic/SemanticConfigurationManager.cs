using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticConfigurationManager : ISemanticConfigurationManager
{
    private readonly IConfiguration _configuration;
    private readonly ICacheService _cache;
    private readonly IAnalysisResultService _analysisResults;
    private readonly ISemanticIntelligenceSystemService _system;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<SemanticConfigurationManager> _logger;

    public SemanticConfigurationManager(
        IConfiguration configuration,
        ICacheService cache,
        IAnalysisResultService analysisResults,
        ISemanticIntelligenceSystemService system,
        IPythonScraperHttpClient pythonClient,
        IServiceProvider serviceProvider,
        ILogger<SemanticConfigurationManager> logger)
    {
        _configuration = configuration;
        _cache = cache;
        _analysisResults = analysisResults;
        _system = system;
        _pythonClient = pythonClient;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<Dictionary<string, object>> GetSemanticIntelligenceConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var semanticConfig = _configuration.GetSection(ConfigurationKeys.SemanticIntelligence);

        var configuration = new Dictionary<string, object>
        {
            ["clustering_enabled"] = semanticConfig.GetValue("ClusteringEnabled", true),
            ["market_intelligence_enabled"] = semanticConfig.GetValue("MarketIntelligenceEnabled", true),
            ["recommendation_engine_enabled"] = semanticConfig.GetValue("RecommendationEngineEnabled", true),
            ["adaptive_learning_enabled"] = semanticConfig.GetValue("AdaptiveLearningEnabled", true),
            ["min_cluster_size"] = semanticConfig.GetValue("MinClusterSize", 3),
            ["similarity_threshold"] = semanticConfig.GetValue("SimilarityThreshold", 0.75),
            ["max_recommendations"] = semanticConfig.GetValue("MaxRecommendations", 10),
            ["recommendation_refresh_hours"] = semanticConfig.GetValue("RecommendationRefreshHours", 24),
            ["market_analysis_frequency_hours"] = semanticConfig.GetValue("MarketAnalysisFrequencyHours", 6),
            ["learning_adaptation_threshold"] = semanticConfig.GetValue("LearningAdaptationThreshold", 0.1),
            ["embedding_model"] = semanticConfig.GetValue("EmbeddingModel", "sentence-transformers"),
            ["clustering_algorithm"] = semanticConfig.GetValue("ClusteringAlgorithm", "dbscan"),
            ["price_prediction_enabled"] = semanticConfig.GetValue("PricePredictionEnabled", true),
            ["trend_analysis_enabled"] = semanticConfig.GetValue("TrendAnalysisEnabled", true),
            ["anomaly_detection_enabled"] = semanticConfig.GetValue("AnomalyDetectionEnabled", true),
            ["configuration_source"] = semanticConfig.Exists() ? "appsettings" : "defaults"
        };

        try
        {
            var healthData = await _system.GetSystemHealthAsync();
            configuration["system_health"] = healthData;

            var recentResults = await _analysisResults.GetRecentAnalysisResultsAsync(100);
            var stats = new { total_analyses = recentResults.Count, generated_at = DateTime.UtcNow };
            configuration["system_statistics"] = stats;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to fetch system health data for configuration");
            configuration["system_health"] = new { status = "unknown", error = ex.Message };
        }

        return configuration;
    }

    public async Task<bool> UpdateSemanticIntelligenceConfigurationAsync(Dictionary<string, object> configuration, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Updating semantic intelligence configuration with {Count} settings", configuration.Count);

            if (configuration.TryGetValue("similarity_threshold", out var thresholdValue) &&
                double.TryParse(thresholdValue.ToString(), out var threshold))
            {
                if (threshold < 0.0 || threshold > 1.0)
                {
                    _logger.LogWarning("Invalid similarity threshold: {Threshold}. Must be between 0.0 and 1.0", threshold);
                    return false;
                }
            }

            if (configuration.TryGetValue("min_cluster_size", out var clusterSizeValue) &&
                int.TryParse(clusterSizeValue.ToString(), out var clusterSize))
            {
                if (clusterSize < 2)
                {
                    _logger.LogWarning("Invalid min_cluster_size: {Size}. Must be at least 2", clusterSize);
                    return false;
                }
            }

            var cacheKey = "semantic_intelligence_config";
            await _cache.SetAsync(cacheKey, configuration, TimeSpan.FromHours(24));

            foreach (var kvp in configuration)
            {
                _logger.LogDebug("Configuration updated: {Key} = {Value}", kvp.Key, kvp.Value);
            }

            await NotifyConfigurationChangeAsync(configuration);

            _logger.LogInformation("Semantic intelligence configuration updated successfully");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update semantic intelligence configuration");
            return false;
        }
    }

    public async Task<bool> ValidateSemanticIntelligenceSetupAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/health"), cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("Python service health check failed: {StatusCode}", response.StatusCode);
                return false;
            }

            try
            {
                await _analysisResults.GetSemanticAnalysisResultsAsync(1, 1);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Database connection test failed");
                return false;
            }

            _logger.LogInformation("Semantic intelligence setup validation passed");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Semantic intelligence setup validation failed");
            return false;
        }
    }

    private async Task NotifyConfigurationChangeAsync(Dictionary<string, object> configuration)
    {
        try
        {
            var hubContext = _serviceProvider.GetService<IHubContext<SemanticIntelligenceHub>>();
            if (hubContext != null)
            {
                await hubContext.Clients.All.SendAsync(SignalRMethods.SemanticIntelligence.ConfigurationUpdated, configuration);
            }

            if (configuration.TryGetValue("clustering_enabled", out var clusteringEnabled))
            {
                _logger.LogInformation("Clustering engine status changed: {Status}", clusteringEnabled);
            }

            if (configuration.TryGetValue("recommendation_engine_enabled", out var recEngineEnabled))
            {
                _logger.LogInformation("Recommendation engine status changed: {Status}", recEngineEnabled);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to notify configuration changes");
        }
    }
}
