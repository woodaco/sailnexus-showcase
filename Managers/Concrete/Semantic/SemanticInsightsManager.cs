using System.Text;
using System.Text.Json;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class SemanticInsightsManager : ISemanticInsightsManager
{
    private readonly ISemanticAnalyticsService _analytics;
    private readonly IMarketIntelligenceResultService _marketIntelligence;
    private readonly IMarketSegmentService _marketSegments;
    private readonly IClusterPersistenceService _clusters;
    private readonly IRecommendationResultService _recommendationResults;
    private readonly IRecommendationItemService _recommendationItems;
    private readonly IAdaptiveLearningResultService _learningResults;
    private readonly IAnalysisResultService _analysisResults;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly ILogger<SemanticInsightsManager> _logger;

    public SemanticInsightsManager(
        ISemanticAnalyticsService analytics,
        IMarketIntelligenceResultService marketIntelligence,
        IMarketSegmentService marketSegments,
        IClusterPersistenceService clusters,
        IRecommendationResultService recommendationResults,
        IRecommendationItemService recommendationItems,
        IAdaptiveLearningResultService learningResults,
        IAnalysisResultService analysisResults,
        IPythonScraperHttpClient pythonClient,
        ILogger<SemanticInsightsManager> logger)
    {
        _analytics = analytics;
        _marketIntelligence = marketIntelligence;
        _marketSegments = marketSegments;
        _clusters = clusters;
        _recommendationResults = recommendationResults;
        _recommendationItems = recommendationItems;
        _learningResults = learningResults;
        _analysisResults = analysisResults;
        _pythonClient = pythonClient;
        _logger = logger;
    }

    public async Task<SemanticInsightsReport> GenerateSemanticInsightsReportAsync(DateTime fromDate, DateTime toDate, List<int>? scraperIds = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var analysisResults = await _analytics.SearchAnalysisResultsAsync(
                analysisTypes: null,
                scraperIds: scraperIds,
                fromDate: fromDate,
                toDate: toDate,
                take: 1000);

            var marketResults = await _marketIntelligence.GetAllMarketIntelligenceResultsAsync();
            var clusterResults = await _clusters.GetAllSemanticClustersAsync();
            var recommendationResults = await _recommendationResults.GetAllSemanticRecommendationResultsAsync();
            var learningStats = await _learningResults.GetLearningSystemStatisticsAsync(fromDate, toDate);

            var report = new SemanticInsightsReport();

            report.Summary = new ReportSummary
            {
                FromDate = fromDate,
                ToDate = toDate,
                TotalAnalysesPerformed = analysisResults.Count(),
                TotalScrapersAnalyzed = analysisResults.Select(r => r.ScraperId).Distinct().Count(),
                AverageConfidenceScore = analysisResults.Any() ? analysisResults.Average(r => (double)r.ConfidenceScore) : 0,
                TotalProcessingTimeMs = analysisResults.Sum(r => r.ProcessingTimeMs),
                SuccessRate = analysisResults.Any() ? (double)analysisResults.Count(r => r.Success) / analysisResults.Count * 100 : 0
            };

            var marketInsights = marketResults.Where(m => m.CreatedAt >= fromDate && m.CreatedAt <= toDate).ToList();
            report.MarketIntelligence = new MarketIntelligenceInsights
            {
                TotalMarketAnalyses = marketInsights.Count,
                SegmentsIdentified = marketInsights.Sum(m => m.MarketSegments.Count),
                CompetitiveInsights = marketInsights.Count(m => m.CompetitiveLandscape != null)
            };

            var recentClusters = clusterResults.Where(c => c.CreatedAt >= fromDate && c.CreatedAt <= toDate).ToList();
            report.SemanticClustering = new SemanticClusteringInsights
            {
                TotalClustersCreated = recentClusters.Count,
                AverageClusterSize = recentClusters.Any() ? recentClusters.Average(c => c.Size) : 0,
                ClusterQualityScore = recentClusters.Any() ? recentClusters.Average(c => (double)c.CoherenceScore) : 0,
                TopClusterTypes = recentClusters
                    .GroupBy(c => c.MarketCategory ?? "Unknown")
                    .Select(g => new ClusterTypeCount { Type = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .Take(5)
                    .ToList()
            };

            var recentRecommendations = recommendationResults.Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate).ToList();
            report.Recommendations = new SemanticRecommendationInsights
            {
                TotalRecommendationsGenerated = recentRecommendations.Sum(r => r.TotalRecommendations),
                AverageConfidence = recentRecommendations.Any() ? recentRecommendations.Average(r => (double)r.ConfidenceScore) : 0,
                UserInteractions = recentRecommendations.Count,
                RecommendationCategories = recentRecommendations
                    .GroupBy(r => r.RecommendationType)
                    .Select(g => new RecommendationCategoryCount { Category = g.Key, Count = g.Count() })
                    .OrderByDescending(x => x.Count)
                    .ToList()
            };

            if (learningStats != null)
            {
                report.AdaptiveLearning = new AdaptiveLearningInsights
                {
                    TotalRules = learningStats.ActiveRules + learningStats.InactiveRules,
                    ActiveRules = learningStats.ActiveRules,
                    AverageSuccessRate = learningStats.RulePerformance.Any() ? learningStats.RulePerformance.Average(r => (double)r.SuccessRate) : 0,
                    TotalApplications = learningStats.RulePerformance.Sum(r => r.ApplicationCount),
                    PerformanceImprovement = (double)learningStats.AveragePerformanceImprovement,
                    TopPerformingRules = learningStats.RulePerformance
                        .OrderByDescending(r => r.SuccessRate)
                        .Take(5)
                        .Select(r => new TopPerformingRule
                        {
                            Name = r.RuleName,
                            SuccessRate = (double)r.SuccessRate,
                            Applications = r.ApplicationCount
                        })
                        .ToList()
                };
            }

            var dailyStats = analysisResults
                .GroupBy(r => r.CreatedAt.Date)
                .Select(g => new
                {
                    date = g.Key,
                    analyses = g.Count(),
                    avg_confidence = g.Average(r => (double)r.ConfidenceScore),
                    avg_processing_time = g.Average(r => r.ProcessingTimeMs)
                })
                .OrderBy(x => x.date)
                .ToList();

            report.PerformanceTrends = new PerformanceTrends
            {
                DailyAnalysisCounts = dailyStats.Select(s => new DailyAnalysisCount { Date = s.date, Analyses = s.analyses }).ToList(),
                ConfidenceTrend = dailyStats.Select(s => new ConfidenceTrend { Date = s.date, Confidence = s.avg_confidence }).ToList(),
                ProcessingTimeTrend = dailyStats.Select(s => new ProcessingTimeTrend { Date = s.date, ProcessingTime = s.avg_processing_time }).ToList()
            };

            var insights = new List<string>();

            if (analysisResults.Any() && analysisResults.Average(r => (double)r.ConfidenceScore) < 0.7)
                insights.Add("Analysis confidence scores are below optimal threshold - consider model retraining");

            if (learningStats?.RulePerformance.Any() == true && learningStats.RulePerformance.Average(r => (double)r.SuccessRate) < 0.8)
                insights.Add("Adaptive learning system performance could be improved through rule optimization");

            if (marketInsights.Count < analysisResults.Count() * 0.1)
                insights.Add("Market intelligence analysis coverage is low - consider expanding analysis scope");

            if (recentClusters.Any() && recentClusters.Average(c => (double)c.CoherenceScore) > 0.9)
                insights.Add("Semantic clustering is performing exceptionally well");

            report.KeyInsights = insights;
            report.GeneratedAt = DateTime.UtcNow;
            report.ReportId = Guid.NewGuid().ToString();

            _logger.LogInformation("Generated semantic insights report covering {Days} days with {AnalysisCount} analyses",
                (toDate - fromDate).Days, analysisResults.Count());

            return report;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating semantic insights report");
            return new SemanticInsightsReport
            {
                KeyInsights = new List<string> { "Failed to generate insights report: " + ex.Message },
                GeneratedAt = DateTime.UtcNow
            };
        }
    }

    public async Task<List<SemanticTrendAnalysisDto>> GetSemanticTrendsAnalysisAsync(DateTime fromDate, DateTime toDate, string trendType = "all", CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                from_date = fromDate.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                to_date = toDate.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                trend_type = trendType
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/trends-analysis"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var trendsResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (trendsResponse != null && trendsResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    var trends = JsonSerializer.Deserialize<List<SemanticTrendAnalysisDto>>(dataElement.GetRawText());
                    return trends ?? new List<SemanticTrendAnalysisDto>();
                }
            }

            return new List<SemanticTrendAnalysisDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic trends analysis");
            return new List<SemanticTrendAnalysisDto>();
        }
    }

    public async Task<SemanticPerformanceMetricsDto> GetSemanticPerformanceMetricsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var queryParams = new List<string>();
            if (fromDate.HasValue)
                queryParams.Add($"from_date={fromDate.Value:yyyy-MM-ddTHH:mm:ssZ}");
            if (toDate.HasValue)
                queryParams.Add($"to_date={toDate.Value:yyyy-MM-ddTHH:mm:ssZ}");

            var queryString = queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "";
            var response = await httpClient.GetAsync(_pythonClient.BuildUrl($"/api/v1/semantic/performance-metrics{queryString}"), cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var metricsResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (metricsResponse != null && metricsResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return JsonSerializer.Deserialize<SemanticPerformanceMetricsDto>(dataElement.GetRawText()) ?? new SemanticPerformanceMetricsDto();
                }
            }

            return new SemanticPerformanceMetricsDto();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting semantic performance metrics");
            return new SemanticPerformanceMetricsDto();
        }
    }

    public async Task<List<SemanticAnalysisResultDto>> GetRecentAnalysesAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting recent semantic analyses with limit {Limit}", limit);

            var results = await _analysisResults.GetRecentAnalysisResultsAsync(limit);

            _logger.LogInformation("Retrieved {Count} recent semantic analyses", results.Count);
            return results;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent semantic analyses");
            return new List<SemanticAnalysisResultDto>();
        }
    }

    public async Task<List<SemanticClusterDto>> GetTopClustersAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting top semantic clusters with limit {Limit}", limit);

            var clusters = await _clusters.GetTopClustersAsync(limit);

            _logger.LogInformation("Retrieved {Count} top semantic clusters", clusters.Count);
            return clusters;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting top semantic clusters");
            return new List<SemanticClusterDto>();
        }
    }

    public async Task<List<MarketSegmentDto>> GetAllMarketSegmentsAsync(string? segmentType = null, int limit = 50, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting all market segments with type {SegmentType} and limit {Limit}",
                segmentType ?? "all", limit);

            var segments = await _marketSegments.SearchMarketSegmentsAsync(
                searchTerm: null,
                segmentType: segmentType,
                minGrowthRate: null,
                skip: 0,
                take: limit);

            _logger.LogInformation("Retrieved {Count} market segments", segments.Count);
            return segments;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all market segments");
            return new List<MarketSegmentDto>();
        }
    }

    public async Task<RecommendationStatisticsDto> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting global recommendation statistics from {FromDate} to {ToDate}",
                fromDate ?? DateTime.MinValue, toDate ?? DateTime.UtcNow);

            var statistics = await _recommendationItems.GetRecommendationStatisticsAsync(fromDate, toDate);

            _logger.LogInformation("Retrieved recommendation statistics: {Total} total, {Viewed} viewed, {Clicked} clicked",
                statistics.TotalRecommendations, statistics.ViewedRecommendations, statistics.ClickedRecommendations);

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recommendation statistics");
            return new RecommendationStatisticsDto();
        }
    }
}
