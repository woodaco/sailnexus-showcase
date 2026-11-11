using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.Catalog;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using SailNexus.Utilities;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class ListingRepository
{

    public override async Task<BoatListing?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .Include(l => l.BlueWaterRating)
            .Include(l => l.Boat)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.Id == id && !l.IsDeleted, cancellationToken);
    }

    /// <summary>
    /// Batch load mirroring <see cref="GetByIdAsync"/>'s include graph. The
    /// generic base only selects the root row, which left the deal-analysis
    /// batch path (POST /api/listings/deal-analyses-batch) without
    /// PriceHistories / BlueWaterRating — silently disabling price-reduction
    /// detection and blue-water scoring on /app/deals. Active, non-deleted
    /// listings only.
    /// </summary>
    public override async Task<List<BoatListing>> GetByIdsAsync(IEnumerable<int> ids, CancellationToken cancellationToken = default)
    {
        var idList = ids?.Distinct().ToList() ?? new List<int>();
        if (idList.Count == 0)
            return new List<BoatListing>();

        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .Include(l => l.BlueWaterRating)
            .Include(l => l.Boat)
            .AsSplitQuery()
            .Where(l => idList.Contains(l.Id) && !l.IsDeleted)
            .ToListAsync(cancellationToken);
    }

    public async Task<BoatListing?> GetByExternalIdAsync(string externalId, string source, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(externalId) || string.IsNullOrEmpty(source))
            return null;

        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.ExternalListingId == externalId &&
                                      l.Source == source &&
                                      !l.IsDeleted, cancellationToken);
    }

    public async Task<BoatListing?> GetByUrlAsync(string sourceUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(sourceUrl))
            return null;

        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.SourceUrl == sourceUrl && !l.IsDeleted, cancellationToken);
    }

    public async Task<BoatListing?> GetByNormalizedUrlAsync(string normalizedUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(normalizedUrl))
            return null;

        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.NormalizedSourceUrl == normalizedUrl && !l.IsDeleted, cancellationToken);
    }

    public async Task<BoatListing?> GetByHINAsync(string normalizedHin, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(normalizedHin))
            return null;

        return await _dbSet
            .Include(l => l.Images)
            .Include(l => l.PriceHistories)
            .AsSplitQuery()
            .FirstOrDefaultAsync(l => l.NormalizedHIN == normalizedHin && !l.IsDeleted, cancellationToken);
    }

    public async Task<List<(BoatListing Listing, decimal SimilarityScore)>> FindPotentialDuplicatesAsync(
        string? make, string? model, int? year, decimal? price, decimal? lengthOverall,
        string? excludeSource = null, int maxResults = 10, CancellationToken cancellationToken = default)
    {
        // Price tolerance: 10%
        const decimal PriceTolerance = 0.10m;
        // Year tolerance: +/-1 year
        const int YearTolerance = 1;
        // Length tolerance: 5%
        const decimal LengthTolerance = 0.05m;

        var query = _dbSet
            .Include(l => l.Images.Where(i => i.IsPrimary))
            .Where(l => l.IsActive && !l.IsDeleted);

        // Exclude specific source for cross-source detection
        if (!string.IsNullOrEmpty(excludeSource))
        {
            query = query.Where(l => l.Source != excludeSource);
        }

        // Apply make filter (case-insensitive contains for fuzzy matching)
        if (!string.IsNullOrEmpty(make))
        {
            var normalizedMake = make.Trim().ToLower();
            query = query.Where(l => l.Make != null && l.Make.ToLower().Contains(normalizedMake));
        }

        // Apply model filter (case-insensitive contains for fuzzy matching)
        if (!string.IsNullOrEmpty(model))
        {
            var normalizedModel = model.Trim().ToLower();
            query = query.Where(l => l.Model != null && l.Model.ToLower().Contains(normalizedModel));
        }

        // Apply year tolerance (+/-1 year)
        if (year.HasValue && year.Value > 0)
        {
            var minYear = year.Value - YearTolerance;
            var maxYear = year.Value + YearTolerance;
            query = query.Where(l => l.Year >= minYear && l.Year <= maxYear);
        }

        // Apply price tolerance (10%)
        if (price.HasValue && price.Value > 0)
        {
            var minPrice = price.Value * (1 - PriceTolerance);
            var maxPrice = price.Value * (1 + PriceTolerance);
            query = query.Where(l => l.Price >= minPrice && l.Price <= maxPrice);
        }

        // Apply length tolerance (5%)
        if (lengthOverall.HasValue && lengthOverall.Value > 0)
        {
            var minLength = lengthOverall.Value * (1 - LengthTolerance);
            var maxLength = lengthOverall.Value * (1 + LengthTolerance);
            query = query.Where(l => l.LengthOverall >= minLength && l.LengthOverall <= maxLength);
        }

        var candidates = await query.Take(maxResults * 2).ToListAsync(cancellationToken);

        // Calculate similarity scores for each candidate
        var scoredResults = new List<(BoatListing Listing, decimal SimilarityScore)>();

        foreach (var candidate in candidates)
        {
            var score = CalculateSimilarityScore(candidate, make, model, year, price, lengthOverall);
            if (score > 0.5m) // Only include matches above 50% similarity
            {
                scoredResults.Add((candidate, score));
            }
        }

        // Return top results sorted by similarity score
        return scoredResults
            .OrderByDescending(r => r.SimilarityScore)
            .Take(maxResults)
            .ToList();
    }

    /// <summary>
    /// Calculate weighted similarity score between candidate listing and search criteria.
    /// Weights: Title 0.18, Price 0.15, Year 0.12, Make 0.10, Model 0.10, Length 0.10, HIN 0.25
    /// </summary>
    private decimal CalculateSimilarityScore(
        BoatListing candidate,
        string? make, string? model, int? year, decimal? price, decimal? lengthOverall)
    {
        decimal totalScore = 0m;
        decimal totalWeight = 0m;

        // Make similarity (weight: 0.10)
        if (!string.IsNullOrEmpty(make) && !string.IsNullOrEmpty(candidate.Make))
        {
            var makeScore = BoatDataNormalizer.CalculateStringSimilarity(make.ToLower(), candidate.Make.ToLower());
            totalScore += makeScore * 0.10m;
            totalWeight += 0.10m;
        }

        // Model similarity (weight: 0.10)
        if (!string.IsNullOrEmpty(model) && !string.IsNullOrEmpty(candidate.Model))
        {
            var modelScore = BoatDataNormalizer.CalculateStringSimilarity(model.ToLower(), candidate.Model.ToLower());
            totalScore += modelScore * 0.10m;
            totalWeight += 0.10m;
        }

        // Year similarity (weight: 0.12)
        if (year.HasValue && year.Value > 0 && candidate.Year.HasValue && candidate.Year.Value > 0)
        {
            var yearDiff = Math.Abs(year.Value - candidate.Year.Value);
            var yearScore = yearDiff == 0 ? 1.0m : yearDiff == 1 ? 0.8m : 0.5m;
            totalScore += yearScore * 0.12m;
            totalWeight += 0.12m;
        }

        // Price similarity (weight: 0.15)
        if (price.HasValue && price.Value > 0 && candidate.Price > 0)
        {
            var priceDiffPercent = Math.Abs(price.Value - candidate.Price) / price.Value;
            var priceScore = priceDiffPercent <= 0.05m ? 1.0m
                           : priceDiffPercent <= 0.10m ? 0.8m
                           : priceDiffPercent <= 0.15m ? 0.6m
                           : 0.3m;
            totalScore += priceScore * 0.15m;
            totalWeight += 0.15m;
        }

        // Length similarity (weight: 0.10)
        if (lengthOverall.HasValue && lengthOverall.Value > 0 && candidate.LengthOverall.HasValue && candidate.LengthOverall.Value > 0)
        {
            var lengthDiffPercent = Math.Abs(lengthOverall.Value - candidate.LengthOverall.Value) / lengthOverall.Value;
            var lengthScore = lengthDiffPercent <= 0.02m ? 1.0m
                            : lengthDiffPercent <= 0.05m ? 0.8m
                            : lengthDiffPercent <= 0.10m ? 0.6m
                            : 0.3m;
            totalScore += lengthScore * 0.10m;
            totalWeight += 0.10m;
        }

        // Normalize by total weight used
        return totalWeight > 0 ? totalScore / totalWeight : 0m;
    }

}
