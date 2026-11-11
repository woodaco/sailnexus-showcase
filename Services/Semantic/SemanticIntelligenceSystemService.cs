using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Semantic;

public sealed class SemanticIntelligenceSystemService : ISemanticIntelligenceSystemService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SemanticIntelligenceSystemService> _logger;
    private readonly ICacheService _cacheService;
    private readonly ISemanticAnalyticsService _analytics;
    private readonly IAnalysisResultService _analysisResults;
    private readonly IClusterPersistenceService _clusters;
    private readonly IMarketSegmentService _marketSegments;
    private readonly IRecommendationResultService _recommendations;
    private readonly IRecommendationItemService _recommendationItems;
    private readonly IAdaptiveLearningResultService _learning;

    public SemanticIntelligenceSystemService(
        SailboatNexusContext context,
        ILogger<SemanticIntelligenceSystemService> logger,
        ICacheService cacheService,
        ISemanticAnalyticsService analytics,
        IAnalysisResultService analysisResults,
        IClusterPersistenceService clusters,
        IMarketSegmentService marketSegments,
        IRecommendationResultService recommendations,
        IRecommendationItemService recommendationItems,
        IAdaptiveLearningResultService learning)
    {
        _context = context;
        _logger = logger;
        _cacheService = cacheService;
        _analytics = analytics;
        _analysisResults = analysisResults;
        _clusters = clusters;
        _marketSegments = marketSegments;
        _recommendations = recommendations;
        _recommendationItems = recommendationItems;
        _learning = learning;
    }

    public async Task<SemanticIntelligenceSystemDto> GetSystemOverviewAsync()
    {
        var last24Hours = DateTime.UtcNow.AddDays(-1);

        var overview = new SemanticIntelligenceSystemDto
        {
            IsAvailable = await CheckSystemHealthAsync(),
            SystemHealth = "healthy",
            LastUpdate = DateTime.UtcNow,
            Components = new SemanticIntelligenceComponentsDto
            {
                SemanticClusteringEngine = true,
                SemanticIntelligenceCoordinator = true,
                MarketIntelligenceAnalyzer = true,
                AdaptiveLearningSystem = true,
                SemanticSearchEngine = true,
                VectorDatabase = true,
                PythonService = true
            },
            Performance = new SemanticIntelligencePerformanceDto
            {
                AverageProcessingTimeMs = await _context.SemanticAnalysisResults
                    .Where(r => r.CreatedAt >= last24Hours)
                    .Select(r => (decimal?)r.ProcessingTimeMs)
                    .AverageAsync() ?? 0m,
                SuccessRate = await CalculateSuccessRateAsync(last24Hours),
                AverageConfidenceScore = await _context.SemanticAnalysisResults
                    .Where(r => r.CreatedAt >= last24Hours && r.Success)
                    .Select(r => (decimal?)r.ConfidenceScore)
                    .AverageAsync() ?? 0m,
                LastOperationAt = await _context.SemanticAnalysisResults
                    .Select(r => (DateTime?)r.CreatedAt)
                    .MaxAsync() ?? DateTime.UtcNow
            },
            RecentActivity = new SemanticIntelligenceActivityDto
            {
                AnalysesLast24Hours = await _context.SemanticAnalysisResults
                    .CountAsync(r => r.CreatedAt >= last24Hours),
                ClustersCreatedLast24Hours = await _context.SemanticClusters
                    .CountAsync(c => c.CreatedAt >= last24Hours),
                RecommendationsGeneratedLast24Hours = await _context.SemanticRecommendationResults
                    .CountAsync(r => r.CreatedAt >= last24Hours),
                LearningEventsLast24Hours = await _context.AdaptiveLearningResults
                    .CountAsync(r => r.CreatedAt >= last24Hours)
            },
            Statistics = await GetSystemStatisticsAsync()
        };

        return overview;
    }

    public async Task<SemanticIntelligenceDashboardDto> GetDashboardDataAsync(SemanticIntelligenceDashboardRequest request)
    {
        var dashboard = new SemanticIntelligenceDashboardDto
        {
            SystemOverview = await GetSystemOverviewAsync(),
            RecentAnalyses = await _analysisResults.GetRecentAnalysisResultsAsync(request.Limit ?? 50),
            TopClusters = await _clusters.GetTopClustersAsync(10),
            TopMarketSegments = await _marketSegments.GetTopMarketSegmentsAsync(10),
            RecentRecommendations = await _recommendations.GetRecommendationsByScraperAsync(
                request.ScraperIds?.FirstOrDefault() ?? 0, 10),
            RecentLearning = await _learning.GetLearningResultsByScraperAsync(
                request.ScraperIds?.FirstOrDefault() ?? 0, 10),
            RecommendationStats = await _recommendationItems.GetRecommendationStatisticsAsync(request.FromDate, request.ToDate),
            LearningStatistics = await _learning.GetLearningSystemStatisticsAsync(request.FromDate, request.ToDate)
        };

        return dashboard;
    }

    public async Task<SemanticIntelligenceHealthDto> GetSystemHealthAsync()
    {
        var overallHealth = await CheckSystemHealthAsync();
        var componentHealths = await GetComponentHealthStatusesAsync();

        var health = new SemanticIntelligenceHealthDto
        {
            IsHealthy = overallHealth,
            OverallStatus = overallHealth ? "healthy" : "degraded",
            LastHealthCheck = DateTime.UtcNow,
            ComponentHealth = componentHealths
        };

        return health;
    }

    private async Task<SemanticIntelligenceStatsDto> GetSystemStatisticsAsync()
    {
        return new SemanticIntelligenceStatsDto
        {
            TotalAnalyses = await _context.SemanticAnalysisResults.CountAsync(),
            TotalClusters = await _context.SemanticClusters.CountAsync(),
            TotalRecommendations = await _context.SemanticRecommendationResults.CountAsync(),
            TotalLearningRules = await _context.AdaptiveLearningRules.CountAsync(),
            TotalMarketSegments = await _context.MarketSegmentResults.CountAsync(),
            AnalysisTypeBreakdown = await _analytics.GetAnalysisTypeBreakdownAsync(),
            SuccessRatesByType = await _analytics.GetSuccessRatesByAnalysisTypeAsync()
        };
    }

    private async Task<decimal> CalculateSuccessRateAsync(DateTime fromDate, DateTime? toDate = null)
    {
        var query = _context.SemanticAnalysisResults
            .Where(r => r.CreatedAt >= fromDate);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var total = await query.CountAsync();
        if (total == 0) return 0;

        var successful = await query.CountAsync(r => r.Success);
        return (decimal)successful / total * 100;
    }

    private async Task<bool> CheckSystemHealthAsync()
    {
        try
        {
            var dbConnectivity = await _context.Database.CanConnectAsync();
            if (!dbConnectivity) return false;

            await _cacheService.SetAsync("health_check_test", DateTime.UtcNow, TimeSpan.FromMinutes(1));

            var recentAnalyses = await _context.SemanticAnalysisResults
                .Where(r => r.CreatedAt >= DateTime.UtcNow.AddHours(-1))
                .CountAsync();

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Health check failed");
            return false;
        }
    }

    private async Task<List<ComponentHealthDto>> GetComponentHealthStatusesAsync()
    {
        var components = new List<ComponentHealthDto>();
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();

        try
        {
            var clusterStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var clusterCount = await _context.SemanticClusters.CountAsync();
            var recentClusterItems = await _context.SemanticClusterItems
                .Where(i => i.CreatedAt >= DateTime.UtcNow.AddDays(-7))
                .CountAsync();
            clusterStopwatch.Stop();

            components.Add(new ComponentHealthDto
            {
                ComponentName = "SemanticClusteringEngine",
                IsHealthy = true,
                Status = clusterCount > 0 ? "operational" : "no_data",
                Details = $"{clusterCount} clusters, {recentClusterItems} items added in last 7 days",
                ResponseTime = clusterStopwatch.ElapsedMilliseconds,
                HealthScore = clusterCount > 0 ? 100m : 50m,
                IsOperational = true,
                LastChecked = DateTime.UtcNow
            });

            var marketStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var recentMarketResults = await _context.MarketIntelligenceResults
                .Where(r => r.CreatedAt >= DateTime.UtcNow.AddHours(-24))
                .CountAsync();
            var totalMarketSegments = await _context.MarketSegmentResults.CountAsync();
            marketStopwatch.Stop();

            components.Add(new ComponentHealthDto
            {
                ComponentName = "MarketIntelligenceAnalyzer",
                IsHealthy = true,
                Status = recentMarketResults > 0 ? "operational" : "no_recent_data",
                Details = $"{recentMarketResults} analyses in last 24h, {totalMarketSegments} total segments",
                ResponseTime = marketStopwatch.ElapsedMilliseconds,
                HealthScore = recentMarketResults > 0 ? 100m : 70m,
                IsOperational = true,
                LastChecked = DateTime.UtcNow
            });

            var recStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var activeRecommendations = await _context.SemanticRecommendationResults
                .Where(r => r.CreatedAt >= DateTime.UtcNow.AddDays(-7))
                .CountAsync();
            var recentInteractions = await _context.SemanticRecommendationItems
                .Where(i => i.LastInteractionAt >= DateTime.UtcNow.AddDays(-7))
                .CountAsync();
            recStopwatch.Stop();

            components.Add(new ComponentHealthDto
            {
                ComponentName = "RecommendationEngine",
                IsHealthy = true,
                Status = activeRecommendations > 0 ? "operational" : "idle",
                Details = $"{activeRecommendations} recommendations in last 7 days, {recentInteractions} interactions",
                ResponseTime = recStopwatch.ElapsedMilliseconds,
                HealthScore = activeRecommendations > 0 ? 100m : 60m,
                IsOperational = true,
                LastChecked = DateTime.UtcNow
            });

            var learningStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var activeRules = await _context.AdaptiveLearningRules
                .Where(r => r.IsActive)
                .CountAsync();
            var totalRules = await _context.AdaptiveLearningRules.CountAsync();
            var recentResults = await _context.AdaptiveLearningResults
                .Where(r => r.CreatedAt >= DateTime.UtcNow.AddDays(-7))
                .CountAsync();
            learningStopwatch.Stop();

            components.Add(new ComponentHealthDto
            {
                ComponentName = "AdaptiveLearningSystem",
                IsHealthy = true,
                Status = activeRules > 0 ? "operational" : "no_rules",
                Details = $"{activeRules}/{totalRules} active rules, {recentResults} results in last 7 days",
                ResponseTime = learningStopwatch.ElapsedMilliseconds,
                HealthScore = activeRules > 0 ? 100m : 50m,
                IsOperational = true,
                LastChecked = DateTime.UtcNow
            });

            var vectorStopwatch = System.Diagnostics.Stopwatch.StartNew();
            var hasClusterItems = await _context.SemanticClusterItems
                .Where(i => i.ItemContentJson != null && i.ItemContentJson != "")
                .Take(1)
                .CountAsync() > 0;
            vectorStopwatch.Stop();

            components.Add(new ComponentHealthDto
            {
                ComponentName = "VectorDatabase",
                IsHealthy = true,
                Status = hasClusterItems ? "operational" : "no_data",
                Details = hasClusterItems ? "Cluster data available" : "No cluster data stored yet",
                ResponseTime = vectorStopwatch.ElapsedMilliseconds,
                HealthScore = hasClusterItems ? 100m : 70m,
                IsOperational = true,
                LastChecked = DateTime.UtcNow
            });
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get component health statuses");

            components.Add(new ComponentHealthDto
            {
                ComponentName = "HealthCheckSystem",
                IsHealthy = false,
                Status = "error",
                Details = $"Health check failed: {ex.Message}",
                ErrorMessage = ex.Message,
                LastChecked = DateTime.UtcNow
            });
        }

        stopwatch.Stop();
        _logger.LogDebug("Component health check completed in {ElapsedMs}ms", stopwatch.ElapsedMilliseconds);

        return components;
    }
}
