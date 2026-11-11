using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class SemanticRecommendationItemRepository
{

    public async Task<bool> TrackInteractionAsync(int recommendationItemId, string interactionType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(interactionType))
            {
                throw new ArgumentException("Interaction type cannot be null or empty", nameof(interactionType));
            }

            _logger.LogDebug("Tracking interaction for recommendation item {ItemId}: {InteractionType}",
                recommendationItemId, interactionType);

            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(sri => sri.Id == recommendationItemId, cancellationToken);

            if (item == null)
            {
                _logger.LogWarning("Recommendation item {ItemId} not found for interaction tracking", recommendationItemId);
                return false;
            }

            // Update interaction tracking
            var interactionData = new Dictionary<string, object>
            {
                ["type"] = interactionType,
                ["timestamp"] = DateTime.UtcNow,
                ["item_id"] = recommendationItemId
            };

            if (metadata != null)
            {
                foreach (var kvp in metadata)
                {
                    interactionData[kvp.Key] = kvp.Value;
                }
            }

            // Update interaction metadata on the item
            var existingInteractions = new List<Dictionary<string, object>>();

            if (!string.IsNullOrEmpty(item.InteractionMetadata))
            {
                try
                {
                    existingInteractions = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(item.InteractionMetadata)
                                         ?? new List<Dictionary<string, object>>();
                }
                catch (JsonException)
                {
                    existingInteractions = new List<Dictionary<string, object>>();
                }
            }

            existingInteractions.Add(interactionData);

            // Keep only the last 50 interactions to prevent excessive data growth
            if (existingInteractions.Count > 50)
            {
                existingInteractions = existingInteractions.TakeLast(50).ToList();
            }

            item.InteractionMetadata = JsonSerializer.Serialize(existingInteractions);
            item.InteractionCount = existingInteractions.Count;
            item.LastInteractionAt = DateTime.UtcNow;
            item.UpdatedAt = DateTime.UtcNow;

            // Update effectiveness score based on interaction type
            UpdateEffectivenessScore(item, interactionType);

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogDebug("Successfully tracked {InteractionType} interaction for recommendation item {ItemId}",
                interactionType, recommendationItemId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error tracking interaction for recommendation item {ItemId}: {InteractionType}",
                recommendationItemId, interactionType);
            return false;
        }
    }

    public async Task<bool> UpdateFeedbackAsync(int recommendationItemId, string feedbackType, Dictionary<string, object>? metadata = null, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(feedbackType))
            {
                throw new ArgumentException("Feedback type cannot be null or empty", nameof(feedbackType));
            }

            _logger.LogDebug("Updating feedback for recommendation item {ItemId}: {FeedbackType}",
                recommendationItemId, feedbackType);

            var item = await _context.SemanticRecommendationItems
                .FirstOrDefaultAsync(sri => sri.Id == recommendationItemId, cancellationToken);

            if (item == null)
            {
                _logger.LogWarning("Recommendation item {ItemId} not found for feedback update", recommendationItemId);
                return false;
            }

            // Create feedback data
            var feedbackData = new Dictionary<string, object>
            {
                ["type"] = feedbackType,
                ["timestamp"] = DateTime.UtcNow,
                ["item_id"] = recommendationItemId
            };

            if (metadata != null)
            {
                foreach (var kvp in metadata)
                {
                    feedbackData[kvp.Key] = kvp.Value;
                }
            }

            // Update feedback metadata
            var existingFeedback = new List<Dictionary<string, object>>();

            if (!string.IsNullOrEmpty(item.FeedbackMetadata))
            {
                try
                {
                    existingFeedback = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(item.FeedbackMetadata)
                                     ?? new List<Dictionary<string, object>>();
                }
                catch (JsonException)
                {
                    existingFeedback = new List<Dictionary<string, object>>();
                }
            }

            existingFeedback.Add(feedbackData);

            // Keep only the last 20 feedback entries
            if (existingFeedback.Count > 20)
            {
                existingFeedback = existingFeedback.TakeLast(20).ToList();
            }

            item.FeedbackMetadata = JsonSerializer.Serialize(existingFeedback);
            item.UpdatedAt = DateTime.UtcNow;

            // Update effectiveness score based on feedback
            UpdateEffectivenessScoreFromFeedback(item, feedbackType);

            await _context.SaveChangesAsync(cancellationToken);

            _logger.LogDebug("Successfully updated {FeedbackType} feedback for recommendation item {ItemId}",
                feedbackType, recommendationItemId);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating feedback for recommendation item {ItemId}: {FeedbackType}",
                recommendationItemId, feedbackType);
            return false;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetWithFeedbackAsync(string feedbackType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(feedbackType))
            {
                throw new ArgumentException("Feedback type cannot be null or empty", nameof(feedbackType));
            }

            _logger.LogDebug("Fetching recommendation items with feedback type: {FeedbackType}", feedbackType);

            var allItems = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                .Where(sri => sri.FeedbackMetadata != null && sri.FeedbackMetadata != "")
                .ToListAsync(cancellationToken);

            var itemsWithFeedback = new List<SemanticRecommendationItem>();

            foreach (var item in allItems)
            {
                try
                {
                    if (string.IsNullOrEmpty(item.FeedbackMetadata)) continue;

                    var feedbacks = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(item.FeedbackMetadata);
                    if (feedbacks?.Any(f => f.ContainsKey("type") &&
                                           f["type"]?.ToString()?.Equals(feedbackType, StringComparison.OrdinalIgnoreCase) == true) == true)
                    {
                        itemsWithFeedback.Add(item);
                    }
                }
                catch (JsonException)
                {
                    continue;
                }
            }

            itemsWithFeedback = itemsWithFeedback.OrderByDescending(sri => sri.EffectivenessScore)
                                                .ThenByDescending(sri => sri.ConfidenceScore)
                                                .ToList();

            _logger.LogDebug("Retrieved {Count} recommendation items with feedback type {FeedbackType}",
                itemsWithFeedback.Count, feedbackType);

            return itemsWithFeedback;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items with feedback type {FeedbackType}", feedbackType);
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItem>> GetByInteractionTypeAsync(string interactionType, CancellationToken cancellationToken = default)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(interactionType))
            {
                throw new ArgumentException("Interaction type cannot be null or empty", nameof(interactionType));
            }

            _logger.LogDebug("Fetching recommendation items with interaction type: {InteractionType}", interactionType);

            var allItems = await _context.SemanticRecommendationItems
                .AsNoTracking()
                .Include(sri => sri.SemanticRecommendationResult)
                .Include(sri => sri.BoatListing)
                .Where(sri => sri.InteractionMetadata != null && sri.InteractionMetadata != "")
                .ToListAsync(cancellationToken);

            var itemsWithInteraction = new List<SemanticRecommendationItem>();

            foreach (var item in allItems)
            {
                try
                {
                    if (string.IsNullOrEmpty(item.InteractionMetadata)) continue;

                    var interactions = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(item.InteractionMetadata);
                    if (interactions?.Any(i => i.ContainsKey("type") &&
                                              i["type"]?.ToString()?.Equals(interactionType, StringComparison.OrdinalIgnoreCase) == true) == true)
                    {
                        itemsWithInteraction.Add(item);
                    }
                }
                catch (JsonException)
                {
                    continue;
                }
            }

            itemsWithInteraction = itemsWithInteraction.OrderByDescending(sri => sri.InteractionCount)
                                                      .ThenByDescending(sri => sri.LastInteractionAt)
                                                      .ToList();

            _logger.LogDebug("Retrieved {Count} recommendation items with interaction type {InteractionType}",
                itemsWithInteraction.Count, interactionType);

            return itemsWithInteraction;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching recommendation items with interaction type {InteractionType}", interactionType);
            throw;
        }
    }

}
