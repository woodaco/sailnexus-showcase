using Microsoft.EntityFrameworkCore;
using SailNexus.DTOs.Analytics;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Utilities;
using System.Globalization;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class MarketAnalysisRepository
{

    public async Task<List<SeasonalPattern>> GetSeasonalPatternsAsync(string? make = null, int yearsToAnalyze = 3, CancellationToken cancellationToken = default)
    {
        var startDate = DateTime.UtcNow.AddYears(-yearsToAnalyze);

        var query = _context.BoatListings.Where(bl => bl.FirstSeenDate >= startDate);

        if (!string.IsNullOrEmpty(make))
            query = query.Where(bl => bl.Make == make);

        var allData = await query.ToListAsync(cancellationToken);

        // Advanced seasonal analysis with multiple metrics
        var monthlyData = allData
            .GroupBy(bl => new { Month = bl.FirstSeenDate.Month, Year = bl.FirstSeenDate.Year })
            .Select(g => new
            {
                Month = g.Key.Month,
                Year = g.Key.Year,
                Date = new DateTime(g.Key.Year, g.Key.Month, 1),
                Listings = g.ToList(),
                ListingCount = g.Count(),
                AveragePrice = g.Average(bl => bl.Price),
                MedianPrice = CalculateMedian(g.Select(bl => bl.Price).ToList()),
                ActiveListings = g.Count(bl => bl.IsActive),
                SoldListings = g.Count(bl => !bl.IsActive),
                PriceVolatility = g.Count() > 1 ? CalculateStandardDeviation(g.Select(bl => bl.Price).ToList(), g.Average(bl => bl.Price)) : 0m
            })
            .ToList();

        // Calculate seasonal patterns by month across all years
        var patterns = Enumerable.Range(1, 12)
            .Select(month =>
            {
                var monthlySubset = monthlyData.Where(md => md.Month == month).ToList();

                if (!monthlySubset.Any())
                {
                    return new SeasonalPattern
                    {
                        Month = month,
                        MonthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month),
                        AveragePrice = 0,
                        ListingCount = 0,
                        SalesCount = 0,
                        AverageDaysOnMarket = 0,
                        SeasonalityIndex = 0
                    };
                }

                // Calculate sophisticated seasonal metrics
                var avgPrice = monthlySubset.Average(ms => ms.AveragePrice);
                var avgListingCount = (int)monthlySubset.Average(ms => ms.ListingCount);
                var totalSales = monthlySubset.Sum(ms => ms.SoldListings);

                // Days on market calculation for this month across years
                var monthListings = monthlySubset.SelectMany(ms => ms.Listings).ToList();
                var soldInMonth = monthListings.Where(l => !l.IsActive).ToList();
                var avgDaysOnMarket = soldInMonth.Any()
                    ? (int)soldInMonth.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days)
                    : 0;

                // Seasonality index using multiple components
                var priceSeasonality = CalculatePriceSeasonality(monthlySubset.Select(ms => ms.AveragePrice).ToList(),
                                                               monthlyData.Select(md => md.AveragePrice).ToList());
                var volumeSeasonality = CalculateVolumeSeasonality(monthlySubset.Select(ms => ms.ListingCount).ToList(),
                                                                 monthlyData.Select(md => md.ListingCount).ToList());
                var velocitySeasonality = CalculateVelocitySeasonality(monthlySubset.Cast<dynamic>().ToList());

                // Weighted seasonality index
                var seasonalityIndex = (priceSeasonality * 0.4m + volumeSeasonality * 0.4m + velocitySeasonality * 0.2m);

                return new SeasonalPattern
                {
                    Month = month,
                    MonthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(month),
                    AveragePrice = avgPrice,
                    ListingCount = avgListingCount,
                    SalesCount = totalSales,
                    AverageDaysOnMarket = avgDaysOnMarket,
                    SeasonalityIndex = Math.Round(seasonalityIndex, 1)
                };
            })
            .OrderBy(sp => sp.Month)
            .ToList();

        // Add trend analysis to each pattern
        foreach (var pattern in patterns)
        {
            var monthData = monthlyData.Where(md => md.Month == pattern.Month)
                                     .OrderBy(md => md.Year)
                                     .ToList();

            if (monthData.Count >= 2)
            {
                // Calculate year-over-year trends for this month
                var prices = monthData.Select(md => (double)md.AveragePrice).ToList();
                var years = Enumerable.Range(0, prices.Count).ToList();
                var regression = CalculateLinearRegression(years, prices);

                // Add trend information (could be stored in extended properties)
                var trendPercent = (decimal)(regression.Slope / prices.Average() * 100);
                // Note: SeasonalPattern model may need extension to store trend data
            }
        }

        return patterns;
    }

    public async Task<DaysOnMarketAnalysis> GetDaysOnMarketAnalysisAsync(
        string make,
        string model,
        (decimal? min, decimal? max)? priceRange = null, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model && !bl.IsActive); // Sold boats

        if (priceRange.HasValue)
        {
            if (priceRange.Value.min.HasValue)
                query = query.Where(bl => bl.Price >= priceRange.Value.min);
            if (priceRange.Value.max.HasValue)
                query = query.Where(bl => bl.Price <= priceRange.Value.max);
        }

        var soldListings = await query.ToListAsync(cancellationToken);

        if (!soldListings.Any())
        {
            return new DaysOnMarketAnalysis
            {
                Make = make,
                Model = model,
                SampleSize = 0
            };
        }

        var daysOnMarketList = soldListings
            .Select(l => (l.LastUpdatedDate - l.FirstSeenDate).Days)
            .Where(days => days >= 0)
            .ToList();

        if (!daysOnMarketList.Any())
        {
            return new DaysOnMarketAnalysis
            {
                Make = make,
                Model = model,
                SampleSize = 0
            };
        }

        return new DaysOnMarketAnalysis
        {
            Make = make,
            Model = model,
            AverageDaysOnMarket = (int)daysOnMarketList.Average(),
            MedianDaysOnMarket = (int)CalculateMedian(daysOnMarketList.Select(d => (decimal)d).ToList()),
            FastestSale = daysOnMarketList.Min(),
            SlowestSale = daysOnMarketList.Max(),
            SampleSize = daysOnMarketList.Count
        };
    }

    // HELPER METHODS

}
