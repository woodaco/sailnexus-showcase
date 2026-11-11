// Seasonal & cost-of-ownership helpers extracted from
// RecommendationManager.Seasonal.cs as part of T-0688. Internal scoped
// service that wraps the historical-pricing queries plus pure-math
// estimators (monthly payment, insurance, maintenance). Shared by
// IPersonalizedRecommendationManager and IMarketTrendsManager.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Models.Common;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationSeasonalHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<RecommendationSeasonalHelpers> _logger;

    public RecommendationSeasonalHelpers(
        SailboatNexusContext context,
        ILogger<RecommendationSeasonalHelpers> logger)
    {
        _context = context;
        _logger = logger;
    }

    public decimal CalculatePricePercentile(decimal price, IEnumerable<decimal> comparablePrices)
    {
        var sortedPrices = comparablePrices.OrderBy(p => p).ToList();
        if (!sortedPrices.Any()) return 50m;

        var position = sortedPrices.Count(p => p <= price);
        return (decimal)position / sortedPrices.Count * 100;
    }

    public string GetSeasonalBuyingContext(int month) => month switch
    {
        12 or 1 or 2 => "Peak buying season - best selection but higher prices",
        3 or 4 => "Spring market - increasing activity and prices",
        5 or 6 or 7 => "Summer peak - highest prices, motivated buyers",
        8 or 9 => "Late summer - still active market with good selection",
        10 or 11 => "Fall opportunity - motivated sellers, better pricing",
        _ => "Market timing varies by region"
    };

    public async Task<string> CalculateMarketVelocityAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        try
        {
            var recentSales = await _context.BoatListings
                .Where(bl => bl.LengthOverall.HasValue && boat.LengthOverall.HasValue &&
                            Math.Abs(bl.LengthOverall.Value - boat.LengthOverall.Value) <= 5 &&
                            !bl.IsActive &&
                            bl.FirstSeenDate >= DateTime.UtcNow.AddMonths(-6))
                .CountAsync(cancellationToken);

            return recentSales switch
            {
                >= 20 => "Fast moving market",
                >= 10 => "Moderate market activity",
                >= 5 => "Slow but steady market",
                _ => "Limited market activity"
            };
        }
        catch
        {
            return "Market velocity unknown";
        }
    }

    public decimal CalculateMonthlyPayment(decimal price, decimal downPayment = 0.2m, decimal interestRate = 0.065m, int termYears = 15)
    {
        var loanAmount = price * (1 - downPayment);
        var monthlyRate = interestRate / 12;
        var totalPayments = termYears * 12;

        if (monthlyRate == 0) return loanAmount / totalPayments;

        return loanAmount * monthlyRate * (decimal)Math.Pow(1 + (double)monthlyRate, totalPayments) /
               ((decimal)Math.Pow(1 + (double)monthlyRate, totalPayments) - 1);
    }

    public decimal CalculateInsuranceEstimate(BoatListing boat)
    {
        var baseRate = boat.Price * 0.0015m;

        if (boat.Year < 1990)
            baseRate *= 1.2m;

        return Math.Round(baseRate / 12, 2);
    }

    public decimal CalculateMaintenanceEstimate(BoatListing boat)
    {
        var baseRate = boat.Price * 0.12m;

        if (boat.Year.HasValue && boat.Year < 1995)
            baseRate *= 1.3m;

        if (boat.LengthOverall > 50)
            baseRate *= 1.2m;

        return Math.Round(baseRate / 12, 2);
    }

    public Season GetCurrentSeason(int month) => month switch
    {
        12 or 1 or 2 => Season.Winter,
        3 or 4 or 5 => Season.Spring,
        6 or 7 or 8 => Season.Summer,
        9 or 10 or 11 => Season.Fall,
        _ => Season.Winter
    };

    public List<string> GenerateSeasonalTrends(Season season, object data) => season switch
    {
        Season.Winter => new()
        {
            "Lowest inventory levels but best negotiating position",
            "Sellers more motivated to close deals before spring",
            "Maintenance and survey opportunities with boats out of water",
            "Best time for major renovations and upgrades"
        },
        Season.Spring => new()
        {
            "Inventory increases rapidly as new listings emerge",
            "Competition among buyers intensifies",
            "Best selection of boats entering the market",
            "Prices begin seasonal upward trend"
        },
        Season.Summer => new()
        {
            "Peak season pricing and highest competition",
            "Limited inventory as boats are actively used",
            "Premium boats command highest prices",
            "Quick decisions required in hot market"
        },
        Season.Fall => new()
        {
            "Sellers rushing to close before winter storage",
            "Good balance of inventory and negotiating power",
            "End-of-season deals on seasonal listings",
            "Optimal time for survey and sea trial"
        },
        _ => new() { "Seasonal market patterns vary by region" }
    };

    public List<string> GenerateBuyingOpportunities(Season season, RecommendationRequest request)
    {
        var opportunities = new List<string>();

        switch (season)
        {
            case Season.Winter:
                opportunities.AddRange(new[]
                {
                    "Target boats that have been on market for 90+ days",
                    "Look for sellers motivated by storage costs",
                    "Consider fixer-uppers at significant discounts",
                    "Negotiate for spring delivery to avoid winter storage"
                });
                break;
            case Season.Spring:
                opportunities.AddRange(new[]
                {
                    "Early spring listings often priced to sell quickly",
                    "Target boats from snowbird sellers heading north",
                    "Look for boats with deferred maintenance needing work",
                    "Consider boats in less popular locations"
                });
                break;
            case Season.Summer:
                opportunities.AddRange(new[]
                {
                    "Focus on boats with mechanical issues during peak season",
                    "Look for distressed sales and urgent relocations",
                    "Consider boats in overpriced markets showing price fatigue",
                    "Target unique or hard-to-categorize boats with limited appeal"
                });
                break;
            case Season.Fall:
                opportunities.AddRange(new[]
                {
                    "End-of-season motivated sellers avoiding winter costs",
                    "Boats that failed to sell during peak season",
                    "Target seasonal markets closing for winter",
                    "Look for sellers facing unexpected life changes"
                });
                break;
        }

        if (request.MaxPrice.HasValue)
        {
            if (request.MaxPrice <= 50000)
                opportunities.Add("Consider older classics needing restoration for long-term value");
            else if (request.MaxPrice <= 200000)
                opportunities.Add("Look for well-maintained boats from careful owners");
            else
                opportunities.Add("Target premium boats with high maintenance requirements");
        }

        return opportunities;
    }

    public List<string> GenerateAvoidanceAdvice(Season season) => season switch
    {
        Season.Winter => new()
        {
            "Avoid rushed decisions due to limited inventory",
            "Don't skip proper survey due to weather constraints",
            "Avoid boats requiring immediate relocation in bad weather",
            "Don't overlook higher storage and transport costs"
        },
        Season.Spring => new()
        {
            "Avoid panic buying in competitive market",
            "Don't skip due diligence due to market pressure",
            "Avoid boats with rushed spring commissioning",
            "Don't ignore maintenance red flags in excitement"
        },
        Season.Summer => new()
        {
            "Avoid peak season premium pricing",
            "Don't compete on overpriced popular models",
            "Avoid boats with deferred maintenance during peak use",
            "Don't rush decisions due to limited inventory"
        },
        Season.Fall => new()
        {
            "Avoid boats with hidden end-of-season damage",
            "Don't skip detailed inspection before winter storage",
            "Avoid deals that seem too good to be true",
            "Don't overlook preparation costs for winter storage"
        },
        _ => new() { "Exercise standard caution regardless of season" }
    };

    public decimal CalculateSeasonalDiscount(Season season, object data)
    {
        var baseDiscount = season switch
        {
            Season.Winter => 20m,
            Season.Fall => 15m,
            Season.Spring => 5m,
            Season.Summer => 0m,
            _ => 10m
        };

        var currentMonth = DateTime.UtcNow.Month;
        var isEndOfSeason = season == Season.Fall && currentMonth >= 10 ||
                           season == Season.Winter && currentMonth <= 2;

        if (isEndOfSeason)
            baseDiscount += 5m;

        return Math.Min(25m, baseDiscount);
    }

    public string GetBestBuyingTime(object data)
    {
        var currentMonth = DateTime.UtcNow.Month;
        var currentSeason = GetCurrentSeason(currentMonth);

        return currentSeason switch
        {
            Season.Winter => "Excellent timing - best deals available now through early spring",
            Season.Spring => "Fair timing - consider waiting for fall if not urgent",
            Season.Summer => "Poor timing - wait for fall/winter unless boat is exceptional",
            Season.Fall => "Good timing - motivated sellers and reasonable inventory",
            _ => "Optimal buying window is October through March"
        };
    }

    public string GetWorstBuyingTime(object data) => "Peak summer months";

    public async Task<List<RegionalSeasonality>> GetRegionalSeasonalityAsync(List<string> locations, CancellationToken cancellationToken = default)
    {
        var seasonalData = new List<RegionalSeasonality>();

        foreach (var location in locations ?? new List<string>())
        {
            try
            {
                var twoYearsAgo = DateTime.UtcNow.AddYears(-2);
                var seasonalPrices = await _context.PriceHistories
                    .Where(ph => ph.BoatListing!.State == location && ph.RecordedDate >= twoYearsAgo)
                    .GroupBy(ph => ph.RecordedDate.Month)
                    .Select(g => new { Month = g.Key, AvgPrice = g.Average(ph => ph.Price) })
                    .ToListAsync(cancellationToken);

                if (seasonalPrices.Any())
                {
                    var winterPrices = seasonalPrices.Where(sp => sp.Month >= 11 || sp.Month <= 2).ToList();
                    var summerPrices = seasonalPrices.Where(sp => sp.Month >= 5 && sp.Month <= 8).ToList();

                    if (winterPrices.Any() && summerPrices.Any())
                    {
                        var winterAvg = winterPrices.Average(sp => sp.AvgPrice);
                        var summerAvg = summerPrices.Average(sp => sp.AvgPrice);

                        var seasonalVariance = winterAvg > 0 ? Math.Abs(summerAvg - winterAvg) / winterAvg * 100 : 0;
                        var winterDiscount = summerAvg > winterAvg && summerAvg > 0 ? (summerAvg - winterAvg) / summerAvg * 100 : 0;

                        seasonalData.Add(new RegionalSeasonality
                        {
                            Location = location,
                            WinterDiscount = winterDiscount,
                            PeakSeason = summerAvg > winterAvg ? "summer" : "winter",
                            SeasonalVariance = seasonalVariance,
                            BestBuyingTime = summerAvg > winterAvg ? "Winter months (Nov-Feb)" : "Summer months (May-Aug)"
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting regional seasonality for {Location}", location);
            }
        }

        return seasonalData;
    }

    public decimal CalculateTrendingScore(int interactions, int views, int favorites, int compares) =>
        (interactions + favorites * 3 + compares * 2) * 10m / 100m;

    public async Task<object> GetHistoricalMarketDataAsync(RecommendationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var oneYearAgo = DateTime.UtcNow.AddYears(-1);
            var query = _context.BoatListings.Where(bl => bl.FirstSeenDate >= oneYearAgo);

            if (request.MinPrice.HasValue)
                query = query.Where(bl => bl.Price >= request.MinPrice.Value);
            if (request.MaxPrice.HasValue)
                query = query.Where(bl => bl.Price <= request.MaxPrice.Value);

            var rawMonthlyData = await query
                .GroupBy(bl => new { bl.FirstSeenDate.Year, bl.FirstSeenDate.Month })
                .Select(g => new
                {
                    g.Key.Year,
                    g.Key.Month,
                    Count = g.Count(),
                    AvgPrice = g.Average(bl => bl.Price),
                    Prices = g.Select(bl => bl.Price).OrderBy(p => p).ToList()
                })
                .OrderBy(x => x.Year).ThenBy(x => x.Month)
                .ToListAsync(cancellationToken);

            var monthlyData = rawMonthlyData.Select(m => new
            {
                m.Year,
                m.Month,
                m.Count,
                m.AvgPrice,
                MedianPrice = m.Prices.Count > 0 ? m.Prices[m.Prices.Count / 2] : 0m
            }).ToList();

            return new
            {
                MonthlyListings = monthlyData,
                TotalListings = monthlyData.Sum(m => m.Count),
                PriceGrowth = monthlyData.Count > 1 ?
                    (monthlyData.Last().AvgPrice - monthlyData.First().AvgPrice) / monthlyData.First().AvgPrice * 100 : 0,
                AvgTimeOnMarket = 45
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting historical market data");
            return new { };
        }
    }

    public MarketTrendPrediction ParseMarketPrediction(string llmResponse, object historicalData) => new();

    public async Task<object> AnalyzeSeasonalPatternsAsync(RecommendationRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var currentMonth = DateTime.UtcNow.Month;
            var twoYearsAgo = DateTime.UtcNow.AddYears(-2);

            var query = _context.BoatListings.Where(bl => bl.FirstSeenDate >= twoYearsAgo);

            if (request.MinPrice.HasValue)
                query = query.Where(bl => bl.Price >= request.MinPrice.Value);
            if (request.MaxPrice.HasValue)
                query = query.Where(bl => bl.Price <= request.MaxPrice.Value);

            var seasonalPatterns = await query
                .GroupBy(bl => bl.FirstSeenDate.Month)
                .Select(g => new
                {
                    Month = g.Key,
                    Count = g.Count(),
                    AvgPrice = g.Average(bl => bl.Price)
                })
                .ToListAsync(cancellationToken);

            var winterMonths = new[] { 11, 12, 1, 2 };
            var springMonths = new[] { 3, 4, 5 };
            var summerMonths = new[] { 6, 7, 8 };
            var fallMonths = new[] { 9, 10 };

            var winterData = seasonalPatterns.Where(sp => winterMonths.Contains(sp.Month));
            var springData = seasonalPatterns.Where(sp => springMonths.Contains(sp.Month));
            var summerData = seasonalPatterns.Where(sp => summerMonths.Contains(sp.Month));
            var fallData = seasonalPatterns.Where(sp => fallMonths.Contains(sp.Month));

            return new
            {
                CurrentSeason = GetCurrentSeason(currentMonth),
                WinterStats = new { Count = winterData.Sum(w => w.Count), AvgPrice = winterData.Any() ? winterData.Average(w => w.AvgPrice) : 0 },
                SpringStats = new { Count = springData.Sum(s => s.Count), AvgPrice = springData.Any() ? springData.Average(s => s.AvgPrice) : 0 },
                SummerStats = new { Count = summerData.Sum(s => s.Count), AvgPrice = summerData.Any() ? summerData.Average(s => s.AvgPrice) : 0 },
                FallStats = new { Count = fallData.Sum(f => f.Count), AvgPrice = fallData.Any() ? fallData.Average(f => f.AvgPrice) : 0 },
                BestBuyingSeason = winterData.Any() && winterData.Average(w => w.AvgPrice) < summerData.Average(s => s.AvgPrice) ? "winter" : "summer",
                SeasonalDiscount = winterData.Any() && summerData.Any() ?
                    Math.Max(0, (summerData.Average(s => s.AvgPrice) - winterData.Average(w => w.AvgPrice)) / summerData.Average(s => s.AvgPrice) * 100) : 0
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing seasonal patterns");
            return new { };
        }
    }
}
