using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Undervalued-listing finder impl. Split out of the old god
/// <c>MarketAnalysisManager.Opportunities</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketOpportunitiesManager : IMarketOpportunitiesManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketOpportunitiesManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketOpportunitiesManager(
        SailboatNexusContext context,
        ILogger<MarketOpportunitiesManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public async Task<MarketOpportunityDto> GetMarketOpportunitiesAsync(MarketOpportunityRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing market opportunities for category: {Category}, budget: {Budget}", request.Category, request.Budget);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:opportunities:{request.Category ?? "all"}:{request.Location ?? "all"}:{request.Budget ?? 0}",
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

                    var budgetValue = request.Budget ?? request.BudgetRange ?? 0m;
                    if (budgetValue > 0)
                    {
                        var minPrice = budgetValue * 0.8m;
                        var maxPrice = budgetValue * 1.2m;
                        query = query.Where(b => b.Price >= minPrice && b.Price <= maxPrice);
                    }

                    var listings = await query
                        .OrderByDescending(b => b.LastUpdatedDate)
                        .ThenByDescending(b => b.Id)
                        .Take(100)
                        .ToListAsync(cancellationToken);

                    if (!listings.Any())
                    {
                        return new MarketOpportunityDto
                        {
                            OpportunityType = "No Opportunities Found",
                            Description = "No listings match the specified criteria",
                            PotentialValue = 0m,
                            RiskScore = 0m,
                            Recommendations = new List<string> { "Broaden search criteria", "Consider different location or category" },
                            Timeframe = "N/A"
                        };
                    }

                    var opportunities = new List<(decimal PotentialValue, decimal RiskScore, string Description)>();

                    foreach (var listing in listings.Take(10))
                    {
                        var similarBoats = listings
                            .Where(b => b.Id != listing.Id)
                            .Where(b =>
                                b.Make == listing.Make && b.Model == listing.Model ||
                                b.LengthOverall.HasValue && listing.LengthOverall.HasValue &&
                                 Math.Abs((double)(b.LengthOverall.Value - listing.LengthOverall.Value)) < 2)
                            .ToList();

                        if (similarBoats.Any())
                        {
                            var expectedPrice = similarBoats.Average(b => b.Price);
                            var potentialValue = expectedPrice - listing.Price;

                            if (potentialValue > expectedPrice * 0.1m)
                            {
                                var daysOnMarket = (DateTime.UtcNow - listing.FirstSeenDate).TotalDays;
                                var ageRisk = listing.Year.HasValue ? Math.Max(0, (DateTime.UtcNow.Year - listing.Year.Value - 20) / 10.0) : 5;
                                var marketTimeRisk = daysOnMarket > 180 ? 3 : daysOnMarket > 90 ? 1 : 0;
                                var riskScore = (decimal)(ageRisk + marketTimeRisk);

                                opportunities.Add((potentialValue, Math.Min(10m, riskScore),
                                    $"{listing.Year} {listing.Make} {listing.Model} - ${listing.Price:N0}"));
                            }
                        }
                    }

                    // MaxBy over an empty list of value tuples throws
                    // ("Sequence contains no elements") instead of yielding
                    // default — guard explicitly so a market with no
                    // undervalued listing falls through to the observation DTO.
                    if (opportunities.Count > 0)
                    {
                        var bestOpportunity = opportunities.MaxBy(o => o.PotentialValue / (o.RiskScore + 1));
                        return new MarketOpportunityDto
                        {
                            OpportunityType = "Undervalued Listing",
                            Description = $"Found {opportunities.Count} undervalued boats. Best: {bestOpportunity.Description}",
                            PotentialValue = bestOpportunity.PotentialValue,
                            RiskScore = bestOpportunity.RiskScore,
                            Recommendations = new List<string>
                            {
                                "Verify boat condition with professional survey",
                                "Check maintenance records and history",
                                "Negotiate based on comparable market prices",
                                "Consider timing for seasonal price advantage"
                            },
                            Timeframe = "1-3 months"
                        };
                    }

                    return new MarketOpportunityDto
                    {
                        OpportunityType = "Market Observation",
                        Description = $"Analyzed {listings.Count} boats in specified range",
                        PotentialValue = 0m,
                        RiskScore = 5m,
                        Recommendations = new List<string>
                        {
                            "Continue monitoring market for price changes",
                            "Set up price alerts for target boats",
                            "Consider expanding search criteria"
                        },
                        Timeframe = "3-6 months"
                    };
                },
                AnalyticsCachePolicy.MarketInsights);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing market opportunities");
            throw;
        }
    }
}
