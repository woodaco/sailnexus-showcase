// Market & timing helpers extracted from
// RecommendationManager.MarketTiming.cs as part of T-0688. Internal scoped
// service that owns the demand/supply analysis, location score, and the
// timing-score ladder. Shared by IPersonalizedRecommendationManager and
// IDealQualityAnalyzer.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Recommendations;

public sealed class RecommendationMarketTimingHelpers
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<RecommendationMarketTimingHelpers> _logger;

    public RecommendationMarketTimingHelpers(
        SailboatNexusContext context,
        ILogger<RecommendationMarketTimingHelpers> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<decimal> CalculateMarketScoreAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        try
        {
            var score = 40m;

            var sixMonthsAgo = DateTime.UtcNow.AddMonths(-6);
            var threeMonthsAgo = DateTime.UtcNow.AddMonths(-3);

            var makeModelDemand = await _context.UserInteractions
                .Where(ui => ui.BoatListing != null &&
                           ui.BoatListing.Make == boat.Make &&
                           ui.BoatListing.Model == boat.Model &&
                           ui.InteractionDate >= sixMonthsAgo)
                .GroupBy(ui => ui.InteractionType)
                .Select(g => new { Type = g.Key, Count = g.Count() })
                .ToListAsync(cancellationToken);

            var demandScore = makeModelDemand.Sum(d => d.Type switch
            {
                "favorite" => d.Count * 5,
                "contact_broker" => d.Count * 8,
                "compare" => d.Count * 3,
                "view" => d.Count * 1,
                "share" => d.Count * 2,
                _ => d.Count * 1
            });

            score += Math.Min(15m, demandScore / 10m);

            var recentDemand = makeModelDemand.Where(d => d.Count > 0).Sum(d => d.Count);
            var previousDemand = await _context.UserInteractions
                .Where(ui => ui.BoatListing != null &&
                           ui.BoatListing.Make == boat.Make &&
                           ui.BoatListing.Model == boat.Model &&
                           ui.InteractionDate >= sixMonthsAgo &&
                           ui.InteractionDate < threeMonthsAgo)
                .CountAsync(cancellationToken);

            if (previousDemand > 0)
            {
                var demandTrend = (decimal)recentDemand / previousDemand;
                if (demandTrend > 1.5m) score += 15m;
                else if (demandTrend > 1.2m) score += 10m;
                else if (demandTrend < 0.7m) score -= 10m;
            }

            var activeSupply = await _context.BoatListings
                .Where(bl => bl.Make == boat.Make &&
                           bl.Model == boat.Model &&
                           bl.IsActive &&
                           bl.Id != boat.Id)
                .CountAsync(cancellationToken);

            if (activeSupply == 0) score += 25m;
            else if (activeSupply <= 2) score += 20m;
            else if (activeSupply <= 5) score += 15m;
            else if (activeSupply <= 10) score += 10m;
            else if (activeSupply > 20) score -= 5m;

            var priceHistory = await _context.PriceHistories
                .Where(ph => ph.BoatListingId == boat.Id &&
                           ph.RecordedDate >= threeMonthsAgo)
                .OrderBy(ph => ph.RecordedDate)
                .ToListAsync(cancellationToken);

            if (priceHistory.Count >= 2)
            {
                var firstPrice = priceHistory.First().Price;
                var priceChange = priceHistory.Last().Price - firstPrice;
                var priceChangePercent = firstPrice > 0 ? Math.Abs(priceChange) / firstPrice : 0;

                if (priceChange > 0 && priceChangePercent > 0.05m)
                    score -= 10m;
                else if (priceChange < 0 && priceChangePercent > 0.10m)
                    score += 15m;
                else if (priceChange < 0 && priceChangePercent > 0.05m)
                    score += 10m;
                else
                    score += 5m;
            }

            var similarBoatPrices = await _context.PriceHistories
                .Where(ph => ph.BoatListing != null &&
                           ph.BoatListing.Make == boat.Make &&
                           ph.BoatListing.LengthOverall >= boat.LengthOverall - 3 &&
                           ph.BoatListing.LengthOverall <= boat.LengthOverall + 3 &&
                           ph.RecordedDate >= threeMonthsAgo)
                .GroupBy(ph => ph.BoatListingId)
                .Where(g => g.Count() >= 2)
                .Select(g => new
                {
                    BoatId = g.Key,
                    PriceChange = g.OrderBy(p => p.RecordedDate).Last().Price - g.OrderBy(p => p.RecordedDate).First().Price
                })
                .ToListAsync(cancellationToken);

            if (similarBoatPrices.Any())
            {
                var avgMarketPriceChange = similarBoatPrices.Average(p => p.PriceChange);
                if (avgMarketPriceChange < -1000) score += 10m;
                else if (avgMarketPriceChange > 1000) score -= 5m;
            }

            var daysOnMarket = (DateTime.UtcNow - boat.FirstSeenDate).Days;

            if (daysOnMarket > 180) score += 15m;
            else if (daysOnMarket > 120) score += 12m;
            else if (daysOnMarket > 90) score += 8m;
            else if (daysOnMarket > 60) score += 5m;
            else if (daysOnMarket < 14) score -= 5m;

            var currentMonth = DateTime.UtcNow.Month;
            var seasonalScore = currentMonth switch
            {
                12 or 1 or 2 => 10m,
                3 or 4 => 5m,
                5 or 6 or 7 or 8 => 0m,
                9 or 10 or 11 => 8m,
                _ => 5m
            };
            score += seasonalScore;

            return Math.Min(100m, Math.Max(0m, score));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating market score for boat {BoatId}", boat.Id);
            return 60m;
        }
    }

    public decimal CalculateLocationScore(BoatListing boat, UserPreferences preferences)
    {
        var score = 50m;

        if (preferences.PreferredLocations.Any())
        {
            var isInPreferredLocation = preferences.PreferredLocations.Any(loc =>
                boat.Country?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true ||
                boat.State?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true ||
                boat.City?.Contains(loc, StringComparison.OrdinalIgnoreCase) == true);

            if (isInPreferredLocation)
                score += 30m;
        }

        var popularStates = new[] { "Florida", "California", "Texas", "North Carolina", "Washington", "Maryland" };
        if (popularStates.Contains(boat.State ?? "", StringComparer.OrdinalIgnoreCase))
            score += 15m;

        var coastalStates = new[] { "Florida", "California", "Texas", "North Carolina", "South Carolina",
                                    "Georgia", "Maine", "New Hampshire", "Massachusetts", "Rhode Island",
                                    "Connecticut", "New York", "New Jersey", "Delaware", "Maryland",
                                    "Virginia", "Washington", "Oregon" };
        if (coastalStates.Contains(boat.State ?? "", StringComparer.OrdinalIgnoreCase))
            score += 10m;

        return Math.Min(100m, Math.Max(0m, score));
    }

    public async Task<decimal> CalculateTimingScoreAsync(BoatListing boat)
    {
        var score = 40m;
        var currentMonth = DateTime.UtcNow.Month;
        var currentDate = DateTime.UtcNow;

        score += await AnalyzeSeasonalTimingAsync(boat, currentMonth);

        var daysOnMarket = (currentDate - boat.FirstSeenDate).Days;
        score += await AnalyzeMarketTimeAsync(boat, daysOnMarket);

        score += await AnalyzePriceMovementTimingAsync(boat);
        score += await AnalyzeRegionalMarketVelocityAsync(boat);
        score += AnalyzeEconomicTiming(currentDate);

        return Math.Min(100m, Math.Max(0m, score));
    }

    public async Task<decimal> AnalyzeSeasonalTimingAsync(BoatListing boat, int currentMonth, CancellationToken cancellationToken = default)
    {
        try
        {
            var historicalPrices = await _context.PriceHistories
                .Where(ph => ph.BoatListing != null &&
                           ph.BoatListing.Make == boat.Make &&
                           ph.BoatListing.Model == boat.Model &&
                           ph.RecordedDate >= DateTime.UtcNow.AddYears(-2))
                .Select(ph => new { ph.Price, ph.RecordedDate.Month })
                .ToListAsync(cancellationToken);

            if (historicalPrices.Any())
            {
                var seasonalAvg = historicalPrices
                    .Where(p => p.Month == currentMonth)
                    .Average(p => p.Price);
                var yearlyAvg = historicalPrices.Average(p => p.Price);

                if (seasonalAvg < yearlyAvg * 0.95m) return 30m;
                if (seasonalAvg < yearlyAvg) return 20m;
                if (seasonalAvg > yearlyAvg * 1.05m) return 5m;
            }

            return currentMonth switch
            {
                12 or 1 or 2 => 30m,
                3 or 4 => 15m,
                11 => 25m,
                10 => 20m,
                5 or 9 => 10m,
                6 or 7 or 8 => 5m,
                _ => 15m
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing seasonal timing for boat {BoatId}", boat.Id);
            return 15m;
        }
    }

    public async Task<decimal> AnalyzeMarketTimeAsync(BoatListing boat, int daysOnMarket, CancellationToken cancellationToken = default)
    {
        try
        {
            var similarBoats = await _context.BoatListings
                .Where(bl => bl.Make == boat.Make &&
                           bl.LengthOverall >= (boat.LengthOverall ?? 0) - 5 &&
                           bl.LengthOverall <= (boat.LengthOverall ?? 0) + 5 &&
                           bl.Price >= boat.Price * 0.8m &&
                           bl.Price <= boat.Price * 1.2m &&
                           bl.IsActive == false &&
                           bl.SoldDate.HasValue)
                .Select(bl => new
                {
                    TimeOnMarket = EF.Functions.DateDiffDay(bl.FirstSeenDate, bl.SoldDate!.Value)
                })
                .ToListAsync(cancellationToken);

            if (similarBoats.Any())
            {
                var avgTimeOnMarket = similarBoats.Average(b => b.TimeOnMarket);
                if (avgTimeOnMarket > 0)
                {
                    var relativeTime = daysOnMarket / avgTimeOnMarket;

                    if (relativeTime > 2.0) return 25m;
                    if (relativeTime > 1.5) return 20m;
                    if (relativeTime > 1.0) return 15m;
                    if (relativeTime < 0.5) return 5m;
                }
            }

            return daysOnMarket switch
            {
                > 365 => 25m,
                > 180 => 20m,
                > 120 => 15m,
                > 60 => 10m,
                > 30 => 8m,
                > 14 => 5m,
                <= 7 => 2m,
                _ => 10m
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing market time for boat {BoatId}", boat.Id);
            return 10m;
        }
    }

    public async Task<decimal> AnalyzePriceMovementTimingAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        try
        {
            var priceHistory = await _context.PriceHistories
                .Where(ph => ph.BoatListingId == boat.Id)
                .OrderBy(ph => ph.RecordedDate)
                .ToListAsync(cancellationToken);

            if (priceHistory.Count < 2) return 10m;

            var originalPrice = priceHistory.First().Price;
            var currentPrice = priceHistory.Last().Price;
            if (originalPrice <= 0) return 10m;
            var priceChange = (currentPrice - originalPrice) / originalPrice;

            var recentDrops = 0;
            for (int i = 1; i < priceHistory.Count; i++)
            {
                if (priceHistory[i].Price < priceHistory[i - 1].Price)
                    recentDrops++;
            }

            var dropScore = recentDrops * 3m;

            var changeScore = priceChange switch
            {
                < -0.15m => 15m,
                < -0.10m => 12m,
                < -0.05m => 8m,
                > 0.05m => 2m,
                _ => 5m
            };

            return Math.Min(20m, dropScore + changeScore);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing price movement timing for boat {BoatId}", boat.Id);
            return 10m;
        }
    }

    public async Task<decimal> AnalyzeRegionalMarketVelocityAsync(BoatListing boat, CancellationToken cancellationToken = default)
    {
        try
        {
            var regionSales = await _context.BoatListings
                .Where(bl => bl.State == boat.State &&
                           bl.City == boat.City &&
                           bl.SoldDate >= DateTime.UtcNow.AddMonths(-6) &&
                           bl.SoldDate.HasValue)
                .Select(bl => new
                {
                    DaysToSell = EF.Functions.DateDiffDay(bl.FirstSeenDate, bl.SoldDate!.Value)
                })
                .ToListAsync(cancellationToken);

            if (regionSales.Any())
            {
                var avgDaysToSell = regionSales.Average(s => s.DaysToSell);

                return avgDaysToSell switch
                {
                    < 30 => 10m,
                    < 60 => 8m,
                    < 120 => 6m,
                    < 180 => 4m,
                    _ => 2m
                };
            }

            return 5m;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing regional market velocity for boat {BoatId}", boat.Id);
            return 5m;
        }
    }

    public decimal AnalyzeEconomicTiming(DateTime currentDate)
    {
        var currentMonth = currentDate.Month;
        var currentYear = currentDate.Year;

        if (currentMonth == 12) return 8m;
        if (currentMonth == 4) return 5m;

        var economicCycleScore = (currentYear % 4) switch
        {
            0 => 6m,
            1 => 8m,
            2 => 5m,
            3 => 7m,
            _ => 5m
        };

        var seasonalEconomicScore = currentMonth switch
        {
            1 => 3m,
            12 => 5m,
            _ => 4m
        };

        return Math.Min(10m, economicCycleScore + seasonalEconomicScore);
    }
}
