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

    public async Task<List<MarketComparable>> GetComparablesForListingAsync(int boatListingId, decimal minSimilarityScore = 0.7m, CancellationToken cancellationToken = default)
    {
        return await _context.MarketComparables
            .AsNoTracking()
            .Where(mc => mc.BoatListingId == boatListingId && mc.SimilarityScore >= minSimilarityScore)
            .OrderByDescending(mc => mc.SimilarityScore)
            .ToListAsync(cancellationToken);
    }

    public async Task AddOrUpdateComparableAsync(MarketComparable comparable, CancellationToken cancellationToken = default)
    {
        var existing = await _context.MarketComparables
            .FirstOrDefaultAsync(mc => mc.BoatListingId == comparable.BoatListingId &&
                                      mc.ComparableListingId == comparable.ComparableListingId, cancellationToken);

        if (existing != null)
        {
            existing.SimilarityScore = comparable.SimilarityScore;
            existing.ComparisonFactors = comparable.ComparisonFactors;
            existing.PriceDifference = comparable.PriceDifference;
            existing.PricePerFootDifference = comparable.PricePerFootDifference;
            existing.AnalysisDate = DateTime.UtcNow;
        }
        else
        {
            comparable.AnalysisDate = DateTime.UtcNow;
            _context.MarketComparables.Add(comparable);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task RemoveOldComparablesAsync(int daysOld = 90, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysOld);
        var oldComparables = await _context.MarketComparables
            .Where(mc => mc.AnalysisDate < cutoffDate)
            .ToListAsync(cancellationToken);

        _context.MarketComparables.RemoveRange(oldComparables);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Removed {Count} old market comparables older than {Days} days",
            oldComparables.Count, daysOld);
    }

    public async Task<List<SimilarListingResult>> GetMostSimilarListingsAsync(int boatListingId, int limit = 10, CancellationToken cancellationToken = default)
    {
        // Get the reference listing
        var referenceListing = await _context.BoatListings
            .FirstOrDefaultAsync(bl => bl.Id == boatListingId, cancellationToken);

        if (referenceListing == null)
            return new List<SimilarListingResult>();

        var lengthLower = referenceListing.LengthOverall.HasValue
            ? referenceListing.LengthOverall.Value * 0.7m : (decimal?)null;
        var lengthUpper = referenceListing.LengthOverall.HasValue
            ? referenceListing.LengthOverall.Value * 1.3m : (decimal?)null;
        var yearLower = referenceListing.Year.HasValue ? referenceListing.Year.Value - 10 : (int?)null;
        var yearUpper = referenceListing.Year.HasValue ? referenceListing.Year.Value + 10 : (int?)null;
        var priceLower = referenceListing.Price > 0 ? referenceListing.Price * 0.5m : 0m;
        var priceUpper = referenceListing.Price > 0 ? referenceListing.Price * 2.0m : decimal.MaxValue;

        var potentialComparables = await _context.BoatListings
            .Where(bl => bl.Id != boatListingId && bl.IsActive)
            .Where(bl =>
                bl.Make == referenceListing.Make
                || (lengthLower != null && bl.LengthOverall >= lengthLower && bl.LengthOverall <= lengthUpper)
                || (yearLower != null && bl.Year >= yearLower && bl.Year <= yearUpper)
                || (bl.Price >= priceLower && bl.Price <= priceUpper)
                || bl.BoatType == referenceListing.BoatType)
            .ToListAsync(cancellationToken);

        var similarityResults = new List<SimilarListingResult>();

        foreach (var comparable in potentialComparables)
        {
            var similarity = CalculateAdvancedSimilarity(referenceListing, comparable);

            if (similarity.SimilarityScore >= 0.3m) // Only include reasonably similar boats
            {
                similarityResults.Add(new SimilarListingResult
                {
                    Listing = comparable,
                    ListingId = comparable.Id,
                    SimilarityScore = similarity.SimilarityScore,
                    SimilarityFactors = similarity.Factors,
                    SimilarityFactorScores = similarity.FactorScores,
                    PriceDifference = comparable.Price - referenceListing.Price,
                    ReasonsSimilar = similarity.Reasons
                });
            }
        }

        // Check existing MarketComparables and update if needed
        var existingComparables = await _context.MarketComparables
            .Where(mc => mc.BoatListingId == boatListingId)
            .Include(mc => mc.ComparableListing)
            .ToListAsync(cancellationToken);

        foreach (var result in similarityResults.Take(limit))
        {
            var existing = existingComparables
                .FirstOrDefault(ec => ec.ComparableListingId == result.ListingId);

            if (existing == null ||
                Math.Abs(existing.SimilarityScore - result.SimilarityScore) > 0.05m)
            {
                await AddOrUpdateComparableAsync(new MarketComparable
                {
                    BoatListingId = boatListingId,
                    ComparableListingId = result.ListingId,
                    SimilarityScore = result.SimilarityScore,
                    PriceDifference = result.PriceDifference,
                    PricePerFootDifference = CalculatePricePerFootDifference(referenceListing, result.Listing),
                    ComparisonFactors = SerializeComparisonFactors(result.SimilarityFactorScores),
                    AnalysisDate = DateTime.UtcNow,
                    AlgorithmVersion = "2.0"
                });
            }
        }

        return similarityResults
            .OrderByDescending(sr => sr.SimilarityScore)
            .Take(limit)
            .ToList();
    }

    // MARKET TREND OPERATIONS

}
