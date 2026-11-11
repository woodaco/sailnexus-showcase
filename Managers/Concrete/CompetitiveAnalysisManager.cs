using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Source-based competitive analysis impl. Split out of the old god
/// <c>MarketAnalysisManager.Competitive</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class CompetitiveAnalysisManager : ICompetitiveAnalysisManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<CompetitiveAnalysisManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public CompetitiveAnalysisManager(
        SailboatNexusContext context,
        ILogger<CompetitiveAnalysisManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public async Task<SemanticDto.CompetitiveAnalysisDto> GetCompetitiveAnalysisAsync(CompetitiveAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Performing competitive analysis for category {Category}, location {Location}", request.Category, request.Location);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:competitive:{request.Category ?? "all"}:{request.Location ?? "all"}:{request.Make ?? "all"}",
                async () =>
                {
                    var query = _context.BoatListings
                        .AsNoTracking()
                        .Where(b => b.IsActive && !b.IsDeleted);

                    if (!string.IsNullOrEmpty(request.Category))
                    {
                        query = query.Where(b => b.BoatType == request.Category);
                    }

                    if (!string.IsNullOrEmpty(request.Location))
                    {
                        query = query.Where(b => b.State == request.Location || b.City == request.Location);
                    }

                    if (!string.IsNullOrEmpty(request.Make))
                    {
                        query = query.Where(b => b.Make == request.Make);
                    }

                    var listings = await query.ToListAsync(cancellationToken);
                    var totalListings = listings.Count;
                    var overallAvgPrice = listings.Count > 0 ? listings.Average(b => b.Price) : 0m;

                    var sourceGroups = listings
                        .Where(b => !string.IsNullOrEmpty(b.Source))
                        .GroupBy(b => b.Source!)
                        .Select(g => new
                        {
                            Name = g.Key,
                            Listings = g.ToList(),
                            Count = g.Count(),
                            AvgPrice = g.Average(b => b.Price),
                            MarketShare = totalListings > 0 ? (decimal)g.Count() / totalListings * 100 : 0m,
                            MinPrice = g.Min(b => b.Price),
                            MaxPrice = g.Max(b => b.Price)
                        })
                        .OrderByDescending(c => c.Count)
                        .Take(request.TopCompetitors)
                        .ToList();

                    var competitors = sourceGroups.Select(sg =>
                    {
                        var priceDiffPercent = overallAvgPrice > 0
                            ? ((sg.AvgPrice - overallAvgPrice) / overallAvgPrice * 100)
                            : 0m;

                        var strengths = new List<string>();
                        var weaknesses = new List<string>();

                        if (sg.MarketShare >= 20) strengths.Add($"Large market share ({sg.MarketShare:F1}%)");
                        if (priceDiffPercent < -5) strengths.Add($"Competitive pricing ({priceDiffPercent:F1}% below avg)");
                        if (sg.Count >= 50) strengths.Add($"High inventory ({sg.Count} listings)");

                        if (sg.MarketShare < 5) weaknesses.Add("Low market presence");
                        if (priceDiffPercent > 15) weaknesses.Add($"Premium pricing ({priceDiffPercent:F1}% above avg)");
                        if (sg.Count < 10) weaknesses.Add("Limited inventory");

                        return new SemanticDto.CompetitorAnalysisDto
                        {
                            CompetitorId = sg.Name.GetHashCode().ToString("X"),
                            CompetitorName = sg.Name,
                            MarketShare = sg.MarketShare,
                            CompetitiveStrength = Math.Min(10m, sg.MarketShare / 10m + (priceDiffPercent < 0 ? 2m : 0m)),
                            CompetitivePosition = sg.MarketShare >= 20 ? "Leader" : sg.MarketShare >= 10 ? "Challenger" : "Niche",
                            KeyStrengths = strengths,
                            KeyWeaknesses = weaknesses,
                            DifferentiationFactors = new List<string>
                            {
                                $"Price range: {sg.MinPrice:C0} - {sg.MaxPrice:C0}",
                                $"Avg price: {sg.AvgPrice:C0}"
                            },
                            Metrics = new SemanticDto.CompetitorMetricsDto
                            {
                                TotalListings = sg.Count,
                                AveragePrice = sg.AvgPrice,
                                PriceCompetitiveness = overallAvgPrice > 0 ? (1m - sg.AvgPrice / overallAvgPrice) * 100m : 0m,
                                DaysOnMarket = 0,
                                InventoryTurnover = 0m,
                                CustomerSatisfaction = 0m
                            }
                        };
                    }).ToList();

                    var competitorShares = sourceGroups.ToDictionary(sg => sg.Name, sg => sg.MarketShare);
                    var marketLeader = sourceGroups.FirstOrDefault()?.Name ?? "Unknown";
                    var hhi = sourceGroups.Sum(sg => sg.MarketShare * sg.MarketShare);

                    var marketShare = new SemanticDto.MarketShareAnalysisDto
                    {
                        TotalMarketSize = totalListings,
                        CompetitorShares = competitorShares,
                        MarketLeader = marketLeader,
                        MarketConcentration = hhi / 10000m,
                        EmergingPlayers = sourceGroups
                            .Where(sg => sg.MarketShare < 5 && sg.Count >= 5)
                            .Select(sg => sg.Name)
                            .ToList()
                    };

                    var topSource = sourceGroups.FirstOrDefault();
                    var competitivePosition = new SemanticDto.CompetitivePositionDto
                    {
                        CoreStrengths = topSource != null
                            ? new List<string>
                            {
                                $"Market leader with {topSource.MarketShare:F1}% share",
                                $"{totalListings} total active listings across all sources"
                            }
                            : new List<string>(),
                        KeyWeaknesses = sourceGroups.Count < 3
                            ? new List<string> { "Limited source diversity" }
                            : new List<string>(),
                        CompetitiveAdvantages = sourceGroups
                            .Where(sg => sg.AvgPrice < overallAvgPrice * 0.9m)
                            .Select(sg => $"{sg.Name} offers pricing {(1 - sg.AvgPrice / overallAvgPrice) * 100:F0}% below market average")
                            .ToList(),
                        VulnerabilityAreas = sourceGroups
                            .Where(sg => sg.MarketShare > 40)
                            .Select(sg => $"High concentration risk: {sg.Name} holds {sg.MarketShare:F1}% market share")
                            .ToList(),
                        OverallPositionScore = Math.Min(10m, (decimal)sourceGroups.Count * 1.5m + (totalListings > 100 ? 3m : 1m))
                    };

                    var recommendations = new List<SemanticDto.StrategicRecommendationDto>();

                    if (sourceGroups.Any(sg => sg.MarketShare > 40))
                    {
                        var dominant = sourceGroups.First(sg => sg.MarketShare > 40);
                        // Diversification impact = how concentrated we are minus how much
                        // alternative supply we already have. Higher concentration with
                        // fewer alternatives → higher impact. Each additional alternative
                        // source subtracts 0.5 points (reflecting marginal diversification
                        // already in place).
                        var concentration = dominant.MarketShare / 100m;
                        var alternativeSources = sourceGroups.Count - 1;
                        var diversificationImpact = Math.Clamp(
                            concentration * 15m - alternativeSources * 0.5m,
                            0m,
                            10m);

                        recommendations.Add(new SemanticDto.StrategicRecommendationDto
                        {
                            RecommendationType = "Diversification",
                            Recommendation = $"{dominant.Name} holds {dominant.MarketShare:F1}% market share — consider expanding source diversity",
                            Priority = "High",
                            ImpactScore = diversificationImpact,
                            Rationale = $"Concentration {dominant.MarketShare:F1}% with {alternativeSources} alternative source(s); each alternative offsets 0.5 impact points",
                            ActionSteps = new List<string> { "Add scrapers for underrepresented sources", "Monitor source health metrics" }
                        });
                    }

                    foreach (var sg in sourceGroups.Where(sg => sg.AvgPrice < overallAvgPrice * 0.85m).Take(2))
                    {
                        // Pricing opportunity impact = revenue at risk in this source
                        // (i.e., how much below-market pricing × inventory we could be
                        // capturing for buyers). $50K of revenue-at-risk = 1 impact
                        // point — chosen so a typical 50-listing source priced 20%
                        // below a $50K boat market (~$500K of risk) lands around the
                        // top of the scale.
                        var discountPct = overallAvgPrice > 0m
                            ? (overallAvgPrice - sg.AvgPrice) / overallAvgPrice * 100m
                            : 0m;
                        var revenueAtRisk = sg.AvgPrice * sg.Count * discountPct / 100m;
                        var pricingImpact = Math.Clamp(revenueAtRisk / 50_000m, 0m, 10m);

                        recommendations.Add(new SemanticDto.StrategicRecommendationDto
                        {
                            RecommendationType = "Pricing Opportunity",
                            Recommendation = $"{sg.Name} average price is {discountPct:F0}% below market — potential deal source",
                            Priority = "Medium",
                            ImpactScore = pricingImpact,
                            Rationale = $"Revenue-at-risk: {revenueAtRisk:C0} across {sg.Count} listings at {discountPct:F0}% discount (1 point ≈ $50K)",
                            ActionSteps = new List<string> { "Set up price alerts for this source", "Analyze listing quality vs price" }
                        });
                    }

                    var threats = sourceGroups
                        .Where(sg => sg.MarketShare > 30)
                        .Select(sg => new SemanticDto.CompetitiveThreatDto
                        {
                            ThreatType = "Market Concentration",
                            Description = $"{sg.Name} dominates with {sg.MarketShare:F1}% share",
                            Severity = sg.MarketShare > 50 ? 0.9m : 0.6m,
                            Probability = 0.7m,
                            Source = sg.Name,
                            MitigationStrategies = new List<string> { "Diversify data sources", "Monitor source availability" }
                        })
                        .ToList();

                    var opportunities = sourceGroups
                        .Where(sg => sg.AvgPrice < overallAvgPrice * 0.9m && sg.Count >= 5)
                        .Select(sg => new SemanticDto.CompetitiveOpportunityDto
                        {
                            OpportunityType = "Value Source",
                            Description = $"{sg.Name} offers {sg.Count} listings at {((1 - sg.AvgPrice / overallAvgPrice) * 100):F0}% below market average",
                            Potential = Math.Min(1m, (overallAvgPrice - sg.AvgPrice) / overallAvgPrice),
                            Feasibility = 0.8m,
                            Market = request.Category ?? "All Categories",
                            RequiredActions = new List<string> { "Monitor this source regularly", "Compare listing quality" }
                        })
                        .ToList();

                    var avgScore = competitors.Count > 0 ? competitors.Average(c => c.CompetitiveStrength) : 0m;

                    return new SemanticDto.CompetitiveAnalysisDto
                    {
                        AnalysisId = Guid.NewGuid().ToString(),
                        AnalysisDate = DateTime.UtcNow,
                        MarketCategory = request.Category ?? "All Categories",
                        AnalysisScope = !string.IsNullOrEmpty(request.Location) ? "Regional" : "National",
                        OverallCompetitiveScore = Math.Min(10m, avgScore),
                        MarketPosition = avgScore >= 6 ? "Competitive" : avgScore >= 3 ? "Developing" : "Emerging",
                        Competitors = competitors,
                        MarketShare = marketShare,
                        CompetitivePosition = competitivePosition,
                        StrategicRecommendations = recommendations,
                        Threats = threats,
                        Opportunities = opportunities
                    };
                },
                AnalyticsCachePolicy.MarketSegments);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing competitive analysis");
            throw;
        }
    }
}
