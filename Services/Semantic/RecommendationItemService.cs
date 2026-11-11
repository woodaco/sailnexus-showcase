using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Semantic;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic;

public sealed class RecommendationItemService : IRecommendationItemService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<RecommendationItemService> _logger;

    public RecommendationItemService(SailboatNexusContext context, ILogger<RecommendationItemService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<List<SemanticRecommendationItemDto>> GetRecommendationItemsAsync(int recommendationResultId)
    {
        var items = await _context.SemanticRecommendationItems
            .Include(i => i.BoatListing)
            .Where(i => i.SemanticRecommendationResultId == recommendationResultId)
            .OrderBy(i => i.RankingPosition)
            .ToListAsync();

        return items.Select(SemanticDtoMappers.MapToSemanticRecommendationItemDto).ToList();
    }

    public async Task<bool> UpdateRecommendationFeedbackAsync(UpdateRecommendationFeedbackRequest request)
    {
        var item = await _context.SemanticRecommendationItems.FindAsync(request.RecommendationItemId);
        if (item == null) return false;

        if (request.IsViewed.HasValue) item.IsViewed = request.IsViewed.Value;
        if (request.IsClicked.HasValue) item.IsClicked = request.IsClicked.Value;
        if (request.IsLiked.HasValue) item.IsLiked = request.IsLiked.Value;
        if (request.UserFeedbackScore.HasValue) item.UserFeedbackScore = request.UserFeedbackScore.Value;

        item.LastInteractionAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();

        _logger.LogDebug("Updated recommendation feedback for item {ItemId}", request.RecommendationItemId);
        return true;
    }

    public async Task<RecommendationStatisticsDto> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null)
    {
        var query = _context.SemanticRecommendationItems.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(i => i.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(i => i.CreatedAt <= toDate.Value);

        var stats = await query
            .GroupBy(i => 1)
            .Select(g => new RecommendationStatisticsDto
            {
                TotalRecommendations = g.Count(),
                ViewedRecommendations = g.Count(i => i.IsViewed),
                ClickedRecommendations = g.Count(i => i.IsClicked),
                LikedRecommendations = g.Count(i => i.IsLiked),
                AverageRelevanceScore = g.Average(i => (decimal?)i.RelevanceScore) ?? 0,
                AverageUserFeedbackScore = g.Average(i => i.UserFeedbackScore) ?? 0
            })
            .FirstOrDefaultAsync();

        if (stats != null)
        {
            stats.ClickThroughRate = stats.TotalRecommendations > 0
                ? (decimal)stats.ClickedRecommendations / stats.TotalRecommendations * 100 : 0;
            stats.LikeRate = stats.TotalRecommendations > 0
                ? (decimal)stats.LikedRecommendations / stats.TotalRecommendations * 100 : 0;
        }

        return stats ?? new RecommendationStatisticsDto();
    }

    public async Task<SemanticRecommendationItemDto> CreateSemanticRecommendationItemAsync(SemanticRecommendationItem item)
    {
        try
        {
            _context.SemanticRecommendationItems.Add(item);
            await _context.SaveChangesAsync();

            return SemanticDtoMappers.MapToSemanticRecommendationItemDto(item);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create semantic recommendation item");
            throw;
        }
    }

    public async Task<List<SemanticRecommendationItemDto>> CreateSemanticRecommendationItemsAsync(List<SemanticRecommendationItem> items)
    {
        try
        {
            _context.SemanticRecommendationItems.AddRange(items);
            await _context.SaveChangesAsync();

            return items.Select(SemanticDtoMappers.MapToSemanticRecommendationItemDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create semantic recommendation items");
            throw;
        }
    }
}
