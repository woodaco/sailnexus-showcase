using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class SemanticRecommendationItemRepository
{

    public async Task<Dictionary<string, object>> GetItemStatisticsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating recommendation item statistics");

            var totalItems = await _context.SemanticRecommendationItems.CountAsync(cancellationToken);

            if (totalItems == 0)
            {
                return new Dictionary<string, object>
                {
                    ["total_items"] = 0,
                    ["average_confidence"] = 0m,
                    ["average_effectiveness"] = 0m
                };
            }

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .ToListAsync(cancellationToken);

            var confidenceScores = items.Select(i => i.ConfidenceScore).ToList();
            var effectivenessScores = items.Select(i => i.EffectivenessScore).ToList();

            var statistics = new Dictionary<string, object>
            {
                ["total_items"] = totalItems,
                ["average_confidence"] = Math.Round(confidenceScores.Average(), 4),
                ["min_confidence"] = confidenceScores.Min(),
                ["max_confidence"] = confidenceScores.Max(),
                ["confidence_std_dev"] = Math.Round(CalculateStandardDeviation(confidenceScores), 4),
                ["items_with_effectiveness_score"] = effectivenessScores.Count,
                ["average_effectiveness"] = effectivenessScores.Any() ? (object)Math.Round(effectivenessScores.Average(), 4) : "N/A",
                ["high_confidence_items"] = items.Count(i => i.ConfidenceScore >= 0.8m),
                ["medium_confidence_items"] = items.Count(i => i.ConfidenceScore >= 0.6m && i.ConfidenceScore < 0.8m),
                ["low_confidence_items"] = items.Count(i => i.ConfidenceScore < 0.6m),
                ["items_with_interactions"] = items.Count(i => i.InteractionCount > 0),
                ["total_interactions"] = items.Sum(i => i.InteractionCount),
                ["items_with_feedback"] = items.Count(i => !string.IsNullOrEmpty(i.FeedbackMetadata)),
                ["avg_interactions_per_item"] = items.Any(i => i.InteractionCount > 0) ?
                    Math.Round(items.Where(i => i.InteractionCount > 0).Average(i => i.InteractionCount), 2) : 0,
                ["created_date_range"] = new
                {
                    earliest = items.Min(i => i.CreatedAt),
                    latest = items.Max(i => i.CreatedAt)
                },
                ["most_recent_interaction"] = items.Where(i => i.LastInteractionAt.HasValue)
                                                  .Select(i => i.LastInteractionAt)
                                                  .DefaultIfEmpty()
                                                  .Max() ?? (object)"N/A",
                ["items_by_recommendation_result"] = await _context.SemanticRecommendationItems
                    .GroupBy(sri => sri.SemanticRecommendationResultId)
                    .CountAsync(cancellationToken)
            };

            _logger.LogDebug("Calculated statistics for {TotalItems} recommendation items", totalItems);

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating recommendation item statistics");
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetMostInteractedAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Fetching {Limit} most interacted recommendation items", limit);

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                    .ThenInclude(bl => bl!.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sri => sri.InteractionCount > 0)
                .OrderByDescending(sri => sri.InteractionCount)
                .ThenByDescending(sri => sri.LastInteractionAt)
                .ThenByDescending(sri => sri.EffectivenessScore)
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Retrieved {Count} most interacted recommendation items", items.Count);

            return items;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching most interacted recommendation items");
            throw;
        }
    }

    public async Task<Dictionary<string, decimal>> GetEffectivenessByTypeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Calculating effectiveness by recommendation type");

            var items = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Where(sri => sri.EffectivenessScore > 0)
                .ToListAsync(cancellationToken);

            var effectivenessByType = new Dictionary<string, decimal>();

            // Group by recommendation result type (if available in the model)
            var typeGroups = items.GroupBy(i => GetRecommendationType(i))
                                 .Where(g => !string.IsNullOrEmpty(g.Key))
                                 .ToList();

            foreach (var group in typeGroups)
            {
                var avgEffectiveness = group.Average(i => i.EffectivenessScore);
                effectivenessByType[group.Key] = Math.Round(avgEffectiveness, 4);
            }

            // If no types found, group by confidence ranges
            if (!effectivenessByType.Any())
            {
                var highConfidenceItems = items.Where(i => i.ConfidenceScore >= 0.8m).ToList();
                var mediumConfidenceItems = items.Where(i => i.ConfidenceScore >= 0.6m && i.ConfidenceScore < 0.8m).ToList();
                var lowConfidenceItems = items.Where(i => i.ConfidenceScore < 0.6m).ToList();

                if (highConfidenceItems.Any())
                {
                    effectivenessByType["high_confidence"] = Math.Round(
                        highConfidenceItems.Average(i => i.EffectivenessScore), 4);
                }

                if (mediumConfidenceItems.Any())
                {
                    effectivenessByType["medium_confidence"] = Math.Round(
                        mediumConfidenceItems.Average(i => i.EffectivenessScore), 4);
                }

                if (lowConfidenceItems.Any())
                {
                    effectivenessByType["low_confidence"] = Math.Round(
                        lowConfidenceItems.Average(i => i.EffectivenessScore), 4);
                }
            }

            _logger.LogDebug("Calculated effectiveness for {TypeCount} recommendation types", effectivenessByType.Count);

            return effectivenessByType;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating effectiveness by recommendation type");
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> FindSimilarItemsAsync(int itemId, int limit = 5, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Finding similar recommendation items for item {ItemId}, limit: {Limit}", itemId, limit);

            var sourceItem = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                .FirstOrDefaultAsync(sri => sri.Id == itemId, cancellationToken);

            if (sourceItem == null)
            {
                _logger.LogWarning("Source recommendation item {ItemId} not found for similarity search", itemId);
                return new List<SemanticRecommendationItem>();
            }

            // Find similar items based on multiple criteria
            var similarItems = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                    .ThenInclude(bl => bl!.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).Take(1))
                .Where(sri => sri.Id != itemId) // Exclude the source item
                .Where(sri =>
                    // Similar confidence score (within 0.2 range)
                    Math.Abs(sri.ConfidenceScore - sourceItem.ConfidenceScore) <= 0.2m &&
                    // Same recommendation result or similar boat characteristics
                    (sri.SemanticRecommendationResultId == sourceItem.SemanticRecommendationResultId ||
                     (sri.BoatListing != null && sourceItem.BoatListing != null &&
                      (sri.BoatListing.Make == sourceItem.BoatListing.Make ||
                       sri.BoatListing.BoatType == sourceItem.BoatListing.BoatType ||
                       Math.Abs((sri.BoatListing.LengthOverall ?? 0) - (sourceItem.BoatListing.LengthOverall ?? 0)) <= 5m)))
                )
                .OrderByDescending(sri => sri.ConfidenceScore)
                .ThenByDescending(sri => sri.EffectivenessScore)
                .Take(limit)
                .ToListAsync(cancellationToken);

            _logger.LogDebug("Found {Count} similar recommendation items for item {ItemId}", similarItems.Count, itemId);

            return similarItems;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error finding similar recommendation items for item {ItemId}", itemId);
            throw;
        }
    }

    public async Task<int> DeleteLowPerformanceItemsAsync(decimal minEffectiveness, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Deleting recommendation items with effectiveness below {MinEffectiveness}", minEffectiveness);

            var itemsToDeleteCount = await _context.SemanticRecommendationItems
                .Where(sri => sri.EffectivenessScore < minEffectiveness)
                .CountAsync(cancellationToken);

            if (itemsToDeleteCount == 0)
            {
                _logger.LogInformation("No recommendation items found with effectiveness below {MinEffectiveness}", minEffectiveness);
                return 0;
            }

            // Perform bulk delete
            var deletedCount = await _context.SemanticRecommendationItems
                .Where(sri => sri.EffectivenessScore < minEffectiveness)
                .ExecuteDeleteAsync();

            _logger.LogInformation("Deleted {DeletedCount} recommendation items with effectiveness below {MinEffectiveness}",
                deletedCount, minEffectiveness);

            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting low performance recommendation items with effectiveness below {MinEffectiveness}",
                minEffectiveness);
            throw;
        }
    }

    public async Task<int> DeleteOrphanedItemsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Deleting orphaned recommendation items without valid recommendation results");

            var orphanedItemsCount = await _context.SemanticRecommendationItems
                .Where(sri => !_context.SemanticRecommendationResults.Any(srr => srr.Id == sri.SemanticRecommendationResultId))
                .CountAsync(cancellationToken);

            if (orphanedItemsCount == 0)
            {
                _logger.LogInformation("No orphaned recommendation items found");
                return 0;
            }

            // Delete orphaned items
            var deletedCount = await _context.SemanticRecommendationItems
                .Where(sri => !_context.SemanticRecommendationResults.Any(srr => srr.Id == sri.SemanticRecommendationResultId))
                .ExecuteDeleteAsync();

            _logger.LogInformation("Deleted {DeletedCount} orphaned recommendation items", deletedCount);

            return deletedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting orphaned recommendation items");
            throw;
        }
    }

    /// <summary>
    /// Get recommendation items with advanced filtering and analytics
    /// </summary>
}
