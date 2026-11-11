using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class SemanticRecommendationItemRepository
{

    public async Task<List<SemanticRecommendationItem>> GetByRecommendationResultAsync(int recommendationResultId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching recommendation items for result ID: {RecommendationResultId}", recommendationResultId);

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                    .ThenInclude(bl => bl!.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(3)) // Include up to 3 images for recommendations
                .Where(sri => sri.SemanticRecommendationResultId == recommendationResultId)
                .OrderByDescending(sri => sri.ConfidenceScore)
                .ThenByDescending(sri => sri.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} recommendation items for result {RecommendationResultId}",
                items.Count, recommendationResultId);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items for result {RecommendationResultId}",
                recommendationResultId);
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetByBoatListingAsync(int boatListingId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching recommendation items for boat listing ID: {BoatListingId}", boatListingId);

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                .Where(sri => sri.BoatListingId == boatListingId)
                .OrderByDescending(sri => sri.ConfidenceScore)
                .ThenByDescending(sri => sri.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} recommendation items for boat listing {BoatListingId}",
                items.Count, boatListingId);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items for boat listing {BoatListingId}",
                boatListingId);
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default)
    {
        try
        {
            if (minConfidence > maxConfidence)
            {
                throw new ArgumentException("Minimum confidence cannot be greater than maximum confidence");
            }

            _logger.LogDebug("Fetching recommendation items with confidence between {MinConfidence} and {MaxConfidence}",
                minConfidence, maxConfidence);

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                    .ThenInclude(bl => bl!.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sri => sri.ConfidenceScore >= minConfidence && sri.ConfidenceScore <= maxConfidence)
                .OrderByDescending(sri => sri.ConfidenceScore)
                .ThenByDescending(sri => sri.CreatedAt)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} recommendation items with confidence between {MinConfidence} and {MaxConfidence}",
                items.Count, minConfidence, maxConfidence);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items by confidence range {MinConfidence}-{MaxConfidence}",
                minConfidence, maxConfidence);
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetByReasonsAsync(string[] reasons, CancellationToken cancellationToken = default)
    {
        try
        {
            if (reasons == null || !reasons.Any())
            {
                throw new ArgumentException("Reasons array cannot be null or empty", nameof(reasons));
            }

            _logger.LogDebug("Fetching recommendation items with reasons: {Reasons}", string.Join(", ", reasons));

            // Convert reasons array to search patterns for JSON field
            var items = new List<SemanticRecommendationItem>();

            // Get all items that might contain any of the specified reasons
            var allItems = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                .Where(sri => sri.Reasons != null)
                .ToListAsync(cancellationToken);

            // Filter items that contain any of the specified reasons
            foreach (var item in allItems)
            {
                try
                {
                    if (string.IsNullOrEmpty(item.Reasons)) continue;

                    var itemReasons = JsonSerializer.Deserialize<string[]>(item.Reasons);
                    if (itemReasons != null && itemReasons.Any(r => reasons.Contains(r, StringComparer.OrdinalIgnoreCase)))
                    {
                        items.Add(item);
                    }
                }
                catch (JsonException)
                {
                    // Skip items with invalid JSON
                    continue;
                }
            }

            items = items.OrderByDescending(sri => sri.ConfidenceScore)
                        .ThenByDescending(sri => sri.CreatedAt)
                        .ToList();

            _logger.LogDebug("Retrieved {Count} recommendation items with specified reasons", items.Count);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items by reasons");
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetTopByConfidenceAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching top {Limit} recommendation items by confidence score", limit);

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                    .ThenInclude(bl => bl!.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .OrderByDescending(sri => sri.ConfidenceScore)
                .ThenByDescending(sri => sri.CreatedAt)
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} top recommendation items by confidence", items.Count);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching top recommendation items by confidence");
            throw;
        }
    }

}
