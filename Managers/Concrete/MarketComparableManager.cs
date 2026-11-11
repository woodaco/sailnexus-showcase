using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for generating and managing market comparable relationships between boat listings
/// This contains the business logic for creating MarketComparable entities that show which boats are similar
/// </summary>
public class MarketComparableManager : IMarketComparableManager
{
    private readonly IMarketAnalysisRepository _marketAnalysisRepository;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketComparableManager> _logger;

    // Similarity thresholds for creating comparable relationships
    private const decimal MinimumSimilarityThreshold = 60m; // 60% minimum similarity to create relationship
    private const int MaxComparablesPerListing = 10;       // Limit to top 10 most similar boats
    private const int CandidatePoolSize = 20;              // Top-N similar listings considered before threshold filtering
    private const int RecentPriceChangeWindowDays = 7;     // Window for "recent price change" rescan
    private const int OldComparableRetentionDays = 90;     // Comparables older than this are pruned
    private const int ProgressLogInterval = 100;           // Emit progress log every N listings
    private const string AlgorithmVersion = "1.0";

    public MarketComparableManager(
        IMarketAnalysisRepository marketAnalysisRepository,
        SailboatNexusContext context,
        ILogger<MarketComparableManager> logger)
    {
        _marketAnalysisRepository = marketAnalysisRepository ?? throw new ArgumentNullException(nameof(marketAnalysisRepository));
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Generate market comparables for a specific boat listing
    /// This finds similar boats and creates MarketComparable relationships
    /// </summary>
    public async Task GenerateComparablesForListingAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Generating market comparables for listing {BoatListingId}", boatListingId);

            // Get the target listing
            var targetListing = await _context.BoatListings
                .Include(bl => bl.Boat)
                .FirstOrDefaultAsync(bl => bl.Id == boatListingId, cancellationToken);

            if (targetListing == null)
            {
                _logger.LogWarning("Listing {BoatListingId} not found", boatListingId);
                return;
            }

            // Find similar listings
            var similarListings = await _marketAnalysisRepository.GetMostSimilarListingsAsync(boatListingId, CandidatePoolSize);

            if (similarListings.Count == 0)
            {
                _logger.LogInformation("No similar listings found for {BoatListingId}", boatListingId);
                return;
            }

            // Create MarketComparable relationships for the most similar boats
            var comparablesCreated = 0;
            foreach (var similar in similarListings.Take(MaxComparablesPerListing))
            {
                if (similar.SimilarityScore >= MinimumSimilarityThreshold)
                {
                    var comparable = await CreateMarketComparableAsync(targetListing, similar);
                    if (comparable != null)
                    {
                        await _marketAnalysisRepository.AddOrUpdateComparableAsync(comparable);
                        comparablesCreated++;
                    }
                }
            }

            _logger.LogInformation("Created {Count} market comparables for listing {BoatListingId}",
                comparablesCreated, boatListingId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating comparables for listing {BoatListingId}", boatListingId);
            throw;
        }
    }

    /// <summary>
    /// Generate market comparables for all active listings
    /// This is typically run as a background job
    /// </summary>
    public async Task GenerateComparablesForAllListingsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting market comparable generation for all active listings");

            var activeListings = await _context.BoatListings
                .Where(bl => bl.IsActive)
                .Select(bl => bl.Id)
                .ToListAsync(cancellationToken);

            var processed = 0;
            var total = activeListings.Count;

            foreach (var listingId in activeListings)
            {
                try
                {
                    await GenerateComparablesForListingAsync(listingId);
                    processed++;

                    if (processed % ProgressLogInterval == 0)
                    {
                        _logger.LogInformation("Processed {Processed}/{Total} listings for market comparables",
                            processed, total);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing listing {ListingId} for comparables", listingId);
                    // Continue with next listing
                }
            }

            _logger.LogInformation("Completed market comparable generation: {Processed}/{Total} listings processed",
                processed, total);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in bulk market comparable generation");
            throw;
        }
    }

    /// <summary>
    /// Update comparables for listings where price has changed
    /// </summary>
    public async Task UpdateComparablesForPriceChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Find listings that have had price changes in the last 7 days
            var recentPriceChanges = await _context.PriceHistories
                .Where(ph => ph.RecordedDate >= DateTime.UtcNow.AddDays(-RecentPriceChangeWindowDays))
                .Select(ph => ph.BoatListingId)
                .Distinct()
                .ToListAsync(cancellationToken);

            _logger.LogInformation("Updating comparables for {Count} listings with recent price changes",
                recentPriceChanges.Count);

            foreach (var listingId in recentPriceChanges)
            {
                await GenerateComparablesForListingAsync(listingId);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating comparables for price changes");
            throw;
        }
    }

    /// <summary>
    /// Get existing comparables for a listing (for display purposes)
    /// </summary>
    public async Task<List<MarketComparable>> GetComparablesForListingAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        return await _marketAnalysisRepository.GetComparablesForListingAsync(boatListingId);
    }

    /// <summary>
    /// Clean up old/invalid comparable relationships
    /// </summary>
    public async Task CleanupOldComparablesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            // Remove comparables older than the retention threshold
            await _marketAnalysisRepository.RemoveOldComparablesAsync(OldComparableRetentionDays);

            // Mark comparables as invalid where one of the listings is no longer active
            var invalidComparables = await _context.MarketComparables
                .Where(mc => mc.IsValid &&
                           (!mc.BoatListing.IsActive || !mc.ComparableListing.IsActive))
                .ToListAsync(cancellationToken);

            foreach (var invalid in invalidComparables)
            {
                invalid.IsValid = false;
            }

            if (invalidComparables.Count > 0)
            {
                await _context.SaveChangesAsync(cancellationToken);
                _logger.LogInformation("Marked {Count} market comparables as invalid due to inactive listings",
                    invalidComparables.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up old comparables");
            throw;
        }
    }

    /// <summary>
    /// Create a MarketComparable entity from similarity result
    /// </summary>
    private async Task<MarketComparable?> CreateMarketComparableAsync(BoatListing targetListing, SimilarListingResult similarResult, CancellationToken cancellationToken = default)
    {
        try
        {
            var comparableListing = await _context.BoatListings
                .FirstOrDefaultAsync(bl => bl.Id == similarResult.ListingId, cancellationToken);

            if (comparableListing == null)
            {
                _logger.LogWarning("Comparable listing {ListingId} not found", similarResult.ListingId);
                return null;
            }

            // Generate comparison factors JSON
            var comparisonFactors = new
            {
                similarity_breakdown = similarResult.SimilarityFactors,
                reasons_similar = similarResult.ReasonsSimilar,
                analysis_date = DateTime.UtcNow,
                algorithm_version = AlgorithmVersion
            };

            // Calculate price differences
            var priceDifference = comparableListing.Price - targetListing.Price;
            decimal? pricePerFootDifference = null;

            if (targetListing.LengthOverall.HasValue && targetListing.LengthOverall.Value > 0 &&
                comparableListing.LengthOverall.HasValue && comparableListing.LengthOverall.Value > 0)
            {
                var targetPricePerFoot = targetListing.Price / targetListing.LengthOverall.Value;
                var comparablePricePerFoot = comparableListing.Price / comparableListing.LengthOverall.Value;
                pricePerFootDifference = comparablePricePerFoot - targetPricePerFoot;
            }

            return new MarketComparable
            {
                BoatListingId = targetListing.Id,
                ComparableListingId = comparableListing.Id,
                SimilarityScore = similarResult.SimilarityScore,
                ComparisonFactors = JsonSerializer.Serialize(comparisonFactors),
                PriceDifference = priceDifference,
                PricePerFootDifference = pricePerFootDifference,
                AnalysisDate = DateTime.UtcNow,
                AlgorithmVersion = AlgorithmVersion,
                IsValid = true
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating MarketComparable for target {TargetId} and comparable {ComparableId}",
                targetListing.Id, similarResult.ListingId);
            return null;
        }
    }
}
