using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Semantic;
using SailNexus.Managers.Abstract.Semantic;
using SailNexus.Managers.Concrete.Semantic.Internal;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Integration;
using SailNexus.Services.Semantic;

namespace SailNexus.Managers.Concrete.Semantic;

public sealed class MarketIntelligenceManager : IMarketIntelligenceManager
{
    private readonly IMarketIntelligenceResultService _marketIntelligence;
    private readonly IMarketSegmentService _marketSegments;
    private readonly IAdaptiveLearningResultService _learningResults;
    private readonly IAnalysisResultService _analysisResults;
    private readonly IListingRepository _listingRepository;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IPythonSemanticHealthManager _health;
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<MarketIntelligenceManager> _logger;

    public MarketIntelligenceManager(
        IMarketIntelligenceResultService marketIntelligence,
        IMarketSegmentService marketSegments,
        IAdaptiveLearningResultService learningResults,
        IAnalysisResultService analysisResults,
        IListingRepository listingRepository,
        IPythonScraperHttpClient pythonClient,
        IPythonSemanticHealthManager health,
        IServiceProvider serviceProvider,
        ILogger<MarketIntelligenceManager> logger)
    {
        _marketIntelligence = marketIntelligence;
        _marketSegments = marketSegments;
        _learningResults = learningResults;
        _analysisResults = analysisResults;
        _listingRepository = listingRepository;
        _pythonClient = pythonClient;
        _health = health;
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task<MarketInsightsDto> GetMarketInsightsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting market insights");

            var marketResults = await _marketIntelligence.GetAllMarketIntelligenceResultsAsync();

            var segments = await _marketSegments.SearchMarketSegmentsAsync(null, null, null, 0, 20);

            var insights = new MarketInsightsDto
            {
                SegmentAnalysis = new MarketSegmentAnalysisDto
                {
                    Segments = segments.Take(10).ToList(),
                    DominantSegment = segments.MaxBy(s => s.MarketSharePercentage) ?? new MarketSegmentDto(),
                    EmergingSegment = segments.MaxBy(s => s.GrowthRate ?? 0) ?? new MarketSegmentDto()
                },
                ConfidenceScore = marketResults.Count > 0 ? (double)marketResults.Average(m => m.ConfidenceScore) : 0.5,
                LastUpdated = DateTime.UtcNow
            };

            _logger.LogInformation("Retrieved market insights: {SegmentCount} segments",
                insights.SegmentAnalysis.Segments.Count);

            return insights;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market insights");
            return new MarketInsightsDto { LastUpdated = DateTime.UtcNow };
        }
    }

    public async Task<MarketInsightsSummaryDto> GetMarketInsightsSummaryAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Generating market insights summary from database");

            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            // T-0107: route the active-listing total through IListingRepository,
            // the same source /api/market/insights uses, so market-analysis and
            // market-intelligence cannot disagree on the corpus size.
            var listingRepository = scope.ServiceProvider.GetRequiredService<IListingRepository>();

            var summary = new MarketInsightsSummaryDto();
            var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
            var sixtyDaysAgo = DateTime.UtcNow.AddDays(-60);

            var currentAvgPrice = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && bl.Price > 0)
                .AverageAsync(bl => (decimal?)bl.Price, cancellationToken) ?? 0;

            var previousAvgPrice = await dbContext.PriceHistories
                .Where(ph => ph.RecordedDate >= sixtyDaysAgo && ph.RecordedDate < thirtyDaysAgo)
                .AverageAsync(ph => (decimal?)ph.Price, cancellationToken) ?? currentAvgPrice;

            if (previousAvgPrice > 0)
            {
                var priceChangePct = (currentAvgPrice - previousAvgPrice) / previousAvgPrice * 100;
                if (priceChangePct > 5)
                {
                    summary.MarketTrend = "Rising";
                    summary.PriceMovement = $"Increasing {Math.Abs(priceChangePct):F1}%";
                }
                else if (priceChangePct < -5)
                {
                    summary.MarketTrend = "Declining";
                    summary.PriceMovement = $"Decreasing {Math.Abs(priceChangePct):F1}%";
                }
                else
                {
                    summary.MarketTrend = "Stable";
                    summary.PriceMovement = $"Stable ({priceChangePct:+0.0;-0.0}%)";
                }
            }

            var totalListings = await listingRepository.CountActiveAsync();
            var newListings = await dbContext.BoatListings
                .CountAsync(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate >= thirtyDaysAgo, cancellationToken);

            var newListingRate = totalListings > 0 ? (decimal)newListings / totalListings * 100 : 0;
            summary.DemandIndicator = newListingRate > 25 ? "High" : newListingRate > 10 ? "Moderate" : "Low";

            var insights = new List<string>();

            if (previousAvgPrice > 0 && currentAvgPrice > 0)
            {
                var direction = currentAvgPrice > previousAvgPrice ? "increased" : "decreased";
                var changePct = Math.Abs((currentAvgPrice - previousAvgPrice) / previousAvgPrice * 100);
                insights.Add($"Average listing price has {direction} by {changePct:F1}% over the past 30 days (now {currentAvgPrice:C0}).");
            }

            insights.Add($"{totalListings:N0} active listings with {newListings:N0} new in the last 30 days ({newListingRate:F0}% turnover).");

            var topMakes = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && !string.IsNullOrEmpty(bl.Make))
                .GroupBy(bl => bl.Make)
                .OrderByDescending(g => g.Count())
                .Take(3)
                .Select(g => new { Make = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            if (topMakes.Any())
            {
                var makesList = string.Join(", ", topMakes.Select(m => $"{m.Make} ({m.Count})"));
                insights.Add($"Top manufacturers by listing count: {makesList}.");
            }

            var month = DateTime.UtcNow.Month;
            var seasonalNote = month switch
            {
                >= 5 and <= 8 => "Peak sailing season - higher demand and prices expected.",
                >= 3 and <= 4 or 9 => "Transitional season - moderate market activity.",
                _ => "Off-season - potential bargains as seller motivation increases."
            };
            insights.Add(seasonalNote);

            var segmentCounts = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && bl.Price > 0)
                .GroupBy(bl => bl.Price < 50000 ? "Budget" :
                               bl.Price < 200000 ? "Mid-Range" :
                               bl.Price < 500000 ? "Luxury" : "Premium")
                .Select(g => new { Segment = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            if (segmentCounts.Count > 0)
            {
                var dominant = segmentCounts.MaxBy(s => s.Count)!;
                insights.Add($"The {dominant.Segment} segment dominates with {dominant.Count} listings ({(totalListings > 0 ? (decimal)dominant.Count / totalListings * 100 : 0):F0}% of market).");
            }

            summary.TopInsights = insights;

            var opportunities = new List<string>();

            var segmentPrices = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && bl.Price > 0)
                .Select(bl => new
                {
                    Segment = bl.Price < 50000 ? "Budget" :
                              bl.Price < 200000 ? "Mid-Range" :
                              bl.Price < 500000 ? "Luxury" : "Premium",
                    bl.Price
                })
                .ToListAsync(cancellationToken);

            var segments = segmentPrices
                .GroupBy(x => x.Segment)
                .Select(g =>
                {
                    var sorted = g.OrderBy(x => x.Price).Select(x => x.Price).ToList();
                    return new
                    {
                        Segment = g.Key,
                        MedianPrice = sorted[sorted.Count / 2],
                        Count = sorted.Count
                    };
                })
                .ToList();

            foreach (var seg in segments.Where(s => s.Count >= 5))
            {
                var threshold = seg.MedianPrice * 0.80m;
                var underpriced = await dbContext.BoatListings
                    .CountAsync(bl => bl.IsActive && !bl.IsDeleted
                        && bl.Price > 0 && bl.Price < threshold
                        && ((bl.Price < 50000 && seg.Segment == "Budget")
                            || (bl.Price >= 50000 && bl.Price < 200000 && seg.Segment == "Mid-Range")
                            || (bl.Price >= 200000 && bl.Price < 500000 && seg.Segment == "Luxury")
                            || (bl.Price >= 500000 && seg.Segment == "Premium")), cancellationToken);

                if (underpriced > 0)
                {
                    opportunities.Add($"{underpriced} potentially underpriced boats in the {seg.Segment} segment (>20% below segment median of {seg.MedianPrice:C0}).");
                }
            }

            if (month >= 10 || month <= 2)
            {
                opportunities.Add("Off-season buying advantage - sellers may be more willing to negotiate.");
            }

            var recentSegmentCounts = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate >= thirtyDaysAgo && bl.Price > 0)
                .GroupBy(bl => bl.Price < 50000 ? "Budget" :
                               bl.Price < 200000 ? "Mid-Range" :
                               bl.Price < 500000 ? "Luxury" : "Premium")
                .Select(g => new { Segment = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            const int SegmentGrowthMinSampleSize = 10;
            foreach (var recentSeg in recentSegmentCounts)
            {
                var totalSeg = segmentCounts.FirstOrDefault(s => s.Segment == recentSeg.Segment);
                if (totalSeg != null && totalSeg.Count >= SegmentGrowthMinSampleSize && recentSeg.Count > 0)
                {
                    var growthRate = (decimal)recentSeg.Count / totalSeg.Count * 100;
                    if (growthRate > 30)
                    {
                        opportunities.Add($"The {recentSeg.Segment} segment is growing rapidly ({growthRate:F0}% of listings are new) - expanding selection available.");
                    }
                }
            }

            summary.KeyOpportunities = opportunities;

            var watchItems = new List<string>();

            foreach (var seg in segmentCounts)
            {
                var recentInSegment = recentSegmentCounts.FirstOrDefault(r => r.Segment == seg.Segment);
                if (seg.Count > 10 && (recentInSegment == null || recentInSegment.Count == 0))
                {
                    watchItems.Add($"No new listings in the {seg.Segment} segment in the past 30 days - supply may be tightening.");
                }
            }

            var priceStdDev = await dbContext.BoatListings
                .Where(bl => bl.IsActive && !bl.IsDeleted && bl.Price > 0)
                .Select(bl => (double)bl.Price)
                .ToListAsync(cancellationToken);

            if (priceStdDev.Count > 5)
            {
                var mean = priceStdDev.Average();
                var stdDev = Math.Sqrt(priceStdDev.Average(x => Math.Pow(x - mean, 2)));
                var cv = mean > 0 ? stdDev / mean : 0;
                if (cv > 0.8)
                {
                    watchItems.Add("High price volatility detected across the market - exercise extra diligence when evaluating deals.");
                }
            }

            var staleListings = await dbContext.BoatListings
                .CountAsync(bl => bl.IsActive && !bl.IsDeleted && bl.FirstSeenDate < sixtyDaysAgo, cancellationToken);
            if (totalListings > 0)
            {
                var stalePct = (decimal)staleListings / totalListings * 100;
                if (stalePct > 50)
                {
                    watchItems.Add($"{stalePct:F0}% of listings are over 60 days old - market may be slow-moving, which could benefit patient buyers.");
                }
            }

            summary.WatchItems = watchItems;

            _logger.LogInformation("Generated market insights summary: {InsightCount} insights, {OpportunityCount} opportunities, {WatchCount} watch items",
                summary.TopInsights.Count, summary.KeyOpportunities.Count, summary.WatchItems.Count);

            return summary;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market insights summary");
            return new MarketInsightsSummaryDto();
        }
    }

    public async Task<LearningSystemStatisticsDto> GetLearningSystemStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting learning system statistics from {FromDate} to {ToDate}",
                fromDate ?? DateTime.MinValue, toDate ?? DateTime.UtcNow);

            var stats = await _learningResults.GetLearningSystemStatisticsAsync(fromDate, toDate);

            _logger.LogInformation("Retrieved learning statistics: {Active} active rules, {Created} rules created",
                stats.ActiveRules, stats.RulesCreated);

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting learning system statistics");
            return new LearningSystemStatisticsDto();
        }
    }

    public async Task<List<AlertDto>> GetSystemAlertsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Getting system alerts");

            var alerts = new List<AlertDto>();

            var health = await _health.GetSystemHealthAsync(cancellationToken);

            if (!health.IsHealthy)
            {
                alerts.Add(new AlertDto
                {
                    Severity = "Warning",
                    Message = $"System health degraded: {health.OverallStatus}",
                    Timestamp = DateTime.UtcNow,
                    AlertType = "SystemHealth"
                });
            }

            var pythonHealth = await _health.GetPythonServiceHealthAsync(cancellationToken);
            if (pythonHealth == null || !pythonHealth.ContainsKey("healthy") || !(bool)pythonHealth["healthy"])
            {
                alerts.Add(new AlertDto
                {
                    Severity = "Error",
                    Message = "Python service is not responding or unhealthy",
                    Timestamp = DateTime.UtcNow,
                    AlertType = "PythonService"
                });
            }

            var recentAnalyses = await _analysisResults.GetRecentAnalysisResultsAsync(limit: 1);
            if (!recentAnalyses.Any() || (DateTime.UtcNow - recentAnalyses[0].CreatedAt).TotalHours > 24)
            {
                alerts.Add(new AlertDto
                {
                    Severity = "Info",
                    Message = "No semantic analyses completed in the last 24 hours",
                    Timestamp = DateTime.UtcNow,
                    AlertType = "DataFreshness"
                });
            }

            _logger.LogInformation("Retrieved {Count} system alerts", alerts.Count);

            return alerts;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system alerts");
            return new List<AlertDto>();
        }
    }

    public async Task<MarketSegmentDto?> GetMarketSegmentInsightsAsync(string segmentName, string segmentType, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                segment_name = segmentName,
                segment_type = segmentType
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/market/segment-insights"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var segmentResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (segmentResponse != null && segmentResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    return new MarketSegmentDto
                    {
                        SegmentName = segmentName,
                        SegmentType = segmentType,
                        MarketSize = SemanticJsonHelpers.ExtractIntField(dataElement, "total_listings") ?? 0,
                        AveragePrice = (decimal?)(SemanticJsonHelpers.ExtractFloatField(dataElement, "average_price") ?? 0.0f),
                        PriceRangeMin = (decimal?)(SemanticJsonHelpers.ExtractFloatField(dataElement, "price_min") ?? 0.0f),
                        PriceRangeMax = (decimal?)(SemanticJsonHelpers.ExtractFloatField(dataElement, "price_max") ?? 0.0f),
                        KeyCharacteristics = SemanticJsonHelpers.ExtractStringListField(dataElement, "popular_features") ?? new List<string>(),
                        DemandLevel = SemanticJsonHelpers.ExtractStringField(dataElement, "market_trend") ?? "Stable",
                        CompetitiveIntensity = SemanticJsonHelpers.ExtractStringField(dataElement, "competitive_level") ?? "Medium",
                        Opportunities = SemanticJsonHelpers.ExtractStringListField(dataElement, "insights") ?? new List<string>(),
                        CreatedAt = DateTime.UtcNow
                    };
                }
            }

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market segment insights for {SegmentName}", segmentName);
            return null;
        }
    }

    public async Task<List<MarketForecastDto>> GetMarketForecastAsync(string marketCategory, int forecastDays = 30, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new
            {
                marketCategory = marketCategory,
                forecastDays = forecastDays
            };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/market-forecast"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var forecastResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (forecastResponse != null && forecastResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement && dataElement.ValueKind == JsonValueKind.Array)
                {
                    var forecasts = new List<MarketForecastDto>();
                    foreach (var item in dataElement.EnumerateArray())
                    {
                        var forecast = new MarketForecastDto
                        {
                            ForecastId = SemanticJsonHelpers.ExtractStringField(item, "forecast_id") ?? Guid.NewGuid().ToString(),
                            MarketCategory = SemanticJsonHelpers.ExtractStringField(item, "market_category") ?? marketCategory,
                            ForecastType = SemanticJsonHelpers.ExtractStringField(item, "forecast_type") ?? "linear_regression",
                            TimeHorizon = SemanticJsonHelpers.ExtractStringField(item, "time_horizon") ?? $"{forecastDays}_days",
                            ForecastDate = DateTime.UtcNow,
                            ValidFrom = DateTime.UtcNow,
                            ValidTo = DateTime.UtcNow.AddDays(forecastDays),
                            ConfidenceLevel = (decimal)(SemanticJsonHelpers.ExtractFloatField(item, "confidence_level") ?? 0.5f)
                        };

                        if (item.TryGetProperty("price_forecast", out var priceForecast))
                        {
                            forecast.PriceForecast = new PriceForecastDto
                            {
                                CurrentAveragePrice = (decimal)(SemanticJsonHelpers.ExtractFloatField(priceForecast, "current_average_price") ?? 0f),
                                ForecastAveragePrice = (decimal)(SemanticJsonHelpers.ExtractFloatField(priceForecast, "forecast_average_price") ?? 0f),
                                ExpectedChange = (decimal)(SemanticJsonHelpers.ExtractFloatField(priceForecast, "expected_change") ?? 0f),
                                ExpectedChangePercentage = (decimal)(SemanticJsonHelpers.ExtractFloatField(priceForecast, "expected_change_percentage") ?? 0f),
                                PriceVolatility = (decimal)(SemanticJsonHelpers.ExtractFloatField(priceForecast, "price_volatility") ?? 0f)
                            };

                            if (priceForecast.TryGetProperty("forecast_points", out var pointsArray) && pointsArray.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var point in pointsArray.EnumerateArray())
                                {
                                    var dateStr = SemanticJsonHelpers.ExtractStringField(point, "date");
                                    var fpDate = dateStr != null && DateTime.TryParse(dateStr, out var parsed) ? parsed : DateTime.UtcNow;

                                    forecast.PriceForecast.ForecastPoints.Add(new PriceForecastDataPointDto
                                    {
                                        Date = fpDate,
                                        ForecastPrice = (decimal)(SemanticJsonHelpers.ExtractFloatField(point, "forecast_price") ?? 0f),
                                        LowerBound = (decimal)(SemanticJsonHelpers.ExtractFloatField(point, "lower_bound") ?? 0f),
                                        UpperBound = (decimal)(SemanticJsonHelpers.ExtractFloatField(point, "upper_bound") ?? 0f),
                                        Confidence = (decimal)(SemanticJsonHelpers.ExtractFloatField(point, "confidence") ?? 0f)
                                    });
                                }
                            }
                        }

                        if (item.TryGetProperty("demand_forecast", out var demandForecast))
                        {
                            forecast.DemandForecast = new DemandForecastDto
                            {
                                CurrentDemandLevel = SemanticJsonHelpers.ExtractIntField(demandForecast, "current_demand_level") ?? 0,
                                ForecastDemandLevel = SemanticJsonHelpers.ExtractIntField(demandForecast, "forecast_demand_level") ?? 0,
                                DemandChangePercentage = (decimal)(SemanticJsonHelpers.ExtractFloatField(demandForecast, "demand_change_percentage") ?? 0f),
                                DemandTrend = SemanticJsonHelpers.ExtractStringField(demandForecast, "demand_trend") ?? "stable",
                                DemandDrivers = SemanticJsonHelpers.ExtractStringListField(demandForecast, "demand_drivers") ?? new List<string>()
                            };
                        }

                        if (item.TryGetProperty("supply_forecast", out var supplyForecast))
                        {
                            forecast.SupplyForecast = new SupplyForecastDto
                            {
                                CurrentSupplyLevel = SemanticJsonHelpers.ExtractIntField(supplyForecast, "current_supply_level") ?? 0,
                                ForecastSupplyLevel = SemanticJsonHelpers.ExtractIntField(supplyForecast, "forecast_supply_level") ?? 0,
                                SupplyChangePercentage = (decimal)(SemanticJsonHelpers.ExtractFloatField(supplyForecast, "supply_change_percentage") ?? 0f),
                                SupplyTrend = SemanticJsonHelpers.ExtractStringField(supplyForecast, "supply_trend") ?? "stable",
                                SupplyConstraints = SemanticJsonHelpers.ExtractStringListField(supplyForecast, "supply_constraints") ?? new List<string>()
                            };
                        }

                        if (item.TryGetProperty("trend_forecasts", out var trendForecasts) && trendForecasts.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var trend in trendForecasts.EnumerateArray())
                            {
                                forecast.TrendForecasts.Add(new TrendForecastDto
                                {
                                    TrendType = SemanticJsonHelpers.ExtractStringField(trend, "trend_type") ?? "",
                                    TrendName = SemanticJsonHelpers.ExtractStringField(trend, "trend_name") ?? "",
                                    ForecastDirection = SemanticJsonHelpers.ExtractStringField(trend, "forecast_direction") ?? "stable",
                                    TrendStrength = (decimal)(SemanticJsonHelpers.ExtractFloatField(trend, "trend_strength") ?? 0f),
                                    Probability = (decimal)(SemanticJsonHelpers.ExtractFloatField(trend, "probability") ?? 0f),
                                    Impact = SemanticJsonHelpers.ExtractStringField(trend, "impact") ?? "low"
                                });
                            }
                        }

                        if (item.TryGetProperty("risk_factors", out var riskFactors) && riskFactors.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var risk in riskFactors.EnumerateArray())
                            {
                                forecast.RiskFactors.Add(new ForecastRiskFactorDto
                                {
                                    RiskType = SemanticJsonHelpers.ExtractStringField(risk, "risk_type") ?? "",
                                    RiskName = SemanticJsonHelpers.ExtractStringField(risk, "risk_name") ?? "",
                                    Description = SemanticJsonHelpers.ExtractStringField(risk, "description") ?? "",
                                    Probability = (decimal)(SemanticJsonHelpers.ExtractFloatField(risk, "probability") ?? 0f),
                                    Impact = SemanticJsonHelpers.ExtractStringField(risk, "impact") ?? "low",
                                    Mitigation = SemanticJsonHelpers.ExtractStringField(risk, "mitigation") ?? ""
                                });
                            }
                        }

                        forecasts.Add(forecast);
                    }
                    return forecasts;
                }
            }

            _logger.LogWarning("Market forecast returned no data for category {Category}", marketCategory);
            return new List<MarketForecastDto>();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market forecast for {MarketCategory}", marketCategory);
            return new List<MarketForecastDto>();
        }
    }

    public async Task<CompetitiveAnalysisDto> GetCompetitiveAnalysisAsync(List<string> competitorIds, CancellationToken cancellationToken = default)
    {
        try
        {
            using var httpClient = _pythonClient.CreateClient();

            var payload = new { competitorIds = competitorIds };

            var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            var response = await httpClient.PostAsync(_pythonClient.BuildUrl($"/api/v1/semantic/competitive-analysis"), jsonContent, cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                var content = await response.Content.ReadAsStringAsync(cancellationToken);
                var analysisResponse = JsonSerializer.Deserialize<Dictionary<string, object>>(content);

                if (analysisResponse != null && analysisResponse.TryGetValue("data", out var dataObj) && dataObj is JsonElement dataElement)
                {
                    var result = new CompetitiveAnalysisDto
                    {
                        AnalysisId = SemanticJsonHelpers.ExtractStringField(dataElement, "analysis_id") ?? Guid.NewGuid().ToString(),
                        AnalysisDate = DateTime.UtcNow,
                        MarketCategory = SemanticJsonHelpers.ExtractStringField(dataElement, "market_category") ?? "all",
                        AnalysisScope = SemanticJsonHelpers.ExtractStringField(dataElement, "analysis_scope") ?? "comprehensive",
                        OverallCompetitiveScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(dataElement, "overall_competitive_score") ?? 0f),
                        MarketPosition = SemanticJsonHelpers.ExtractStringField(dataElement, "market_position") ?? "unknown"
                    };

                    if (dataElement.TryGetProperty("competitors", out var competitorsArray) && competitorsArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var comp in competitorsArray.EnumerateArray())
                        {
                            var competitor = new CompetitorAnalysisDto
                            {
                                CompetitorId = SemanticJsonHelpers.ExtractStringField(comp, "competitor_id") ?? "",
                                CompetitorName = SemanticJsonHelpers.ExtractStringField(comp, "competitor_name") ?? "",
                                MarketShare = (decimal)(SemanticJsonHelpers.ExtractFloatField(comp, "market_share") ?? 0f),
                                CompetitiveStrength = (decimal)(SemanticJsonHelpers.ExtractFloatField(comp, "competitive_strength") ?? 0f),
                                CompetitivePosition = SemanticJsonHelpers.ExtractStringField(comp, "competitive_position") ?? "",
                                KeyStrengths = SemanticJsonHelpers.ExtractStringListField(comp, "key_strengths") ?? new List<string>(),
                                KeyWeaknesses = SemanticJsonHelpers.ExtractStringListField(comp, "key_weaknesses") ?? new List<string>(),
                                DifferentiationFactors = SemanticJsonHelpers.ExtractStringListField(comp, "differentiation_factors") ?? new List<string>()
                            };

                            if (comp.TryGetProperty("metrics", out var metrics))
                            {
                                competitor.Metrics = new CompetitorMetricsDto
                                {
                                    TotalListings = SemanticJsonHelpers.ExtractIntField(metrics, "total_listings") ?? 0,
                                    AveragePrice = (decimal)(SemanticJsonHelpers.ExtractFloatField(metrics, "average_price") ?? 0f),
                                    PriceCompetitiveness = (decimal)(SemanticJsonHelpers.ExtractFloatField(metrics, "price_competitiveness") ?? 0f),
                                    DaysOnMarket = SemanticJsonHelpers.ExtractIntField(metrics, "days_on_market") ?? 0,
                                    InventoryTurnover = (decimal)(SemanticJsonHelpers.ExtractFloatField(metrics, "inventory_turnover") ?? 0f),
                                    CustomerSatisfaction = (decimal)(SemanticJsonHelpers.ExtractFloatField(metrics, "customer_satisfaction") ?? 0f)
                                };
                            }

                            result.Competitors.Add(competitor);
                        }
                    }

                    if (dataElement.TryGetProperty("market_share", out var marketShareElement))
                    {
                        result.MarketShare = new MarketShareAnalysisDto
                        {
                            TotalMarketSize = (decimal)(SemanticJsonHelpers.ExtractFloatField(marketShareElement, "total_market_size") ?? 0f),
                            MarketLeader = SemanticJsonHelpers.ExtractStringField(marketShareElement, "market_leader") ?? "",
                            MarketConcentration = (decimal)(SemanticJsonHelpers.ExtractFloatField(marketShareElement, "market_concentration") ?? 0f),
                            EmergingPlayers = SemanticJsonHelpers.ExtractStringListField(marketShareElement, "emerging_players") ?? new List<string>()
                        };

                        if (marketShareElement.TryGetProperty("competitor_shares", out var sharesElement) && sharesElement.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in sharesElement.EnumerateObject())
                            {
                                if (prop.Value.ValueKind == JsonValueKind.Number && prop.Value.TryGetDecimal(out var shareVal))
                                {
                                    result.MarketShare.CompetitorShares[prop.Name] = shareVal;
                                }
                            }
                        }
                    }

                    if (dataElement.TryGetProperty("competitive_position", out var positionElement))
                    {
                        result.CompetitivePosition = new CompetitivePositionDto
                        {
                            CoreStrengths = SemanticJsonHelpers.ExtractStringListField(positionElement, "core_strengths") ?? new List<string>(),
                            KeyWeaknesses = SemanticJsonHelpers.ExtractStringListField(positionElement, "key_weaknesses") ?? new List<string>(),
                            CompetitiveAdvantages = SemanticJsonHelpers.ExtractStringListField(positionElement, "competitive_advantages") ?? new List<string>(),
                            VulnerabilityAreas = SemanticJsonHelpers.ExtractStringListField(positionElement, "vulnerability_areas") ?? new List<string>(),
                            OverallPositionScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(positionElement, "overall_position_score") ?? 0f)
                        };
                    }

                    if (dataElement.TryGetProperty("strategic_recommendations", out var recsArray) && recsArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var rec in recsArray.EnumerateArray())
                        {
                            result.StrategicRecommendations.Add(new StrategicRecommendationDto
                            {
                                RecommendationType = SemanticJsonHelpers.ExtractStringField(rec, "recommendation_type") ?? "",
                                Recommendation = SemanticJsonHelpers.ExtractStringField(rec, "recommendation") ?? "",
                                Priority = SemanticJsonHelpers.ExtractStringField(rec, "priority") ?? "medium",
                                ImpactScore = (decimal)(SemanticJsonHelpers.ExtractFloatField(rec, "impact_score") ?? 0f),
                                Rationale = SemanticJsonHelpers.ExtractStringField(rec, "rationale") ?? "",
                                ActionSteps = SemanticJsonHelpers.ExtractStringListField(rec, "action_steps") ?? new List<string>()
                            });
                        }
                    }

                    if (dataElement.TryGetProperty("threats", out var threatsArray) && threatsArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var threat in threatsArray.EnumerateArray())
                        {
                            result.Threats.Add(new CompetitiveThreatDto
                            {
                                ThreatType = SemanticJsonHelpers.ExtractStringField(threat, "threat_type") ?? "",
                                Description = SemanticJsonHelpers.ExtractStringField(threat, "description") ?? "",
                                Severity = (decimal)(SemanticJsonHelpers.ExtractFloatField(threat, "severity") ?? 0f),
                                Probability = (decimal)(SemanticJsonHelpers.ExtractFloatField(threat, "probability") ?? 0f),
                                Source = SemanticJsonHelpers.ExtractStringField(threat, "source") ?? "",
                                MitigationStrategies = SemanticJsonHelpers.ExtractStringListField(threat, "mitigation_strategies") ?? new List<string>()
                            });
                        }
                    }

                    if (dataElement.TryGetProperty("opportunities", out var oppsArray) && oppsArray.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var opp in oppsArray.EnumerateArray())
                        {
                            result.Opportunities.Add(new CompetitiveOpportunityDto
                            {
                                OpportunityType = SemanticJsonHelpers.ExtractStringField(opp, "opportunity_type") ?? "",
                                Description = SemanticJsonHelpers.ExtractStringField(opp, "description") ?? "",
                                Potential = (decimal)(SemanticJsonHelpers.ExtractFloatField(opp, "potential") ?? 0f),
                                Feasibility = (decimal)(SemanticJsonHelpers.ExtractFloatField(opp, "feasibility") ?? 0f),
                                Market = SemanticJsonHelpers.ExtractStringField(opp, "market") ?? "",
                                RequiredActions = SemanticJsonHelpers.ExtractStringListField(opp, "required_actions") ?? new List<string>()
                            });
                        }
                    }

                    return result;
                }
            }

            _logger.LogWarning("Competitive analysis returned no data");
            return new CompetitiveAnalysisDto
            {
                AnalysisId = Guid.NewGuid().ToString(),
                AnalysisDate = DateTime.UtcNow,
                MarketPosition = "no_data"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting competitive analysis");
            return new CompetitiveAnalysisDto
            {
                AnalysisId = Guid.NewGuid().ToString(),
                AnalysisDate = DateTime.UtcNow,
                MarketPosition = "error"
            };
        }
    }

    public async Task<MarketSentimentDto> GetMarketSentimentAsync(int days = 30, string? category = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting market sentiment analysis for {Days} days, category: {Category}", days, category);

        var now = DateTime.UtcNow;
        var windowStart = now.AddDays(-days);
        var priorWindowStart = now.AddDays(-days * 2);

        var currentCount = await _listingRepository.CountCreatedSinceAsync(windowStart, cancellationToken);
        var priorCount = await _listingRepository.CountCreatedSinceAsync(priorWindowStart, cancellationToken) - currentCount;

        if (currentCount == 0 && priorCount <= 0)
        {
            return new MarketSentimentDto
            {
                SentimentScore = 0m,
                SentimentLabel = "InsufficientData",
                KeyFactors = new List<string> { $"No listings created in the last {days * 2} days" },
                LastUpdated = now,
            };
        }

        var priceChangePct = await _listingRepository.GetPriceChangePercentageAsync(days, cancellationToken);

        var volumeChangePct = priorCount > 0
            ? ((decimal)(currentCount - priorCount) / priorCount) * 100m
            : 0m;

        var priceComponent = Math.Clamp(priceChangePct / 20m, -1m, 1m);
        var volumeComponent = Math.Clamp(volumeChangePct / 20m, -1m, 1m);
        var score = Math.Round((priceComponent * 0.6m) + (volumeComponent * 0.4m), 3);

        var label = score >= 0.3m ? "Positive"
            : score <= -0.3m ? "Negative"
            : "Neutral";

        var factors = new List<string>
        {
            $"Avg price change: {priceChangePct:+0.0;-0.0;0.0}% over {days}d",
            $"Listing volume change: {volumeChangePct:+0.0;-0.0;0.0}% over {days}d",
            $"Listings this window: {currentCount} (prior: {priorCount})",
        };
        if (!string.IsNullOrWhiteSpace(category))
        {
            factors.Add($"Category filter requested: {category} (applied at presentation layer)");
        }

        return new MarketSentimentDto
        {
            SentimentScore = score,
            SentimentLabel = label,
            KeyFactors = factors,
            LastUpdated = now,
        };
    }
}
