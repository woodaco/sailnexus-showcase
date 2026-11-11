using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing semantic recommendation results
/// </summary>
public class SemanticRecommendationRepository : GenericRepository<SemanticRecommendationResult>, ISemanticRecommendationRepository
{
    public SemanticRecommendationRepository(SailboatNexusContext context) : base(context)
    {
    }

    /// <summary>
    /// Get recommendation results by analysis result ID
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Where(r => r.ScraperRunId == analysisResultId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recommendation results by recommendation type
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetByRecommendationTypeAsync(string recommendationType, CancellationToken cancellationToken = default)
    {
        if (Enum.TryParse<RecommendationType>(recommendationType, true, out var enumValue))
        {
            return await _context.SemanticRecommendationResults
                .Include(r => r.RecommendationItems)
                .Where(r => r.RecommendationType == enumValue)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync(cancellationToken);
        }
        return new List<SemanticRecommendationResult>();
    }

    /// <summary>
    /// Get recommendation results by user preferences (searches in context)
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetByUserPreferencesAsync(string userPreferences, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Where(r => r.RecommendationContext.Contains(userPreferences))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recommendation results with confidence score above threshold
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetByMinConfidenceAsync(decimal minConfidence, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Where(r => r.ConfidenceScore >= minConfidence)
            .OrderByDescending(r => r.ConfidenceScore)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recent recommendation results
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recommendation results by context
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetByContextAsync(string context, CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Where(r => r.RecommendationContext.ToLower().Contains(context.ToLower()))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get personalized recommendations for a user
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> GetPersonalizedRecommendationsAsync(string userId, Dictionary<string, object> preferences, int maxRecommendations = 10, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .Where(r => r.RecommendationType == RecommendationType.Personalized);

        // Filter by context if preferences contain keywords
        if (preferences.ContainsKey("boatType"))
        {
            var boatType = preferences["boatType"].ToString();
            query = query.Where(r => r.RecommendationContext.Contains(boatType!));
        }

        return await query
            .OrderByDescending(r => r.ConfidenceScore)
            .ThenByDescending(r => r.CreatedAt)
            .Take(maxRecommendations)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recommendation statistics
    /// </summary>
    public async Task<Dictionary<string, object>> GetRecommendationStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticRecommendationResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var stats = new Dictionary<string, object>
        {
            ["totalRecommendations"] = await query.CountAsync(cancellationToken),
            ["averageConfidenceScore"] = await query.Select(r => r.ConfidenceScore).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["successfulRecommendations"] = await query.CountAsync(r => r.Success, cancellationToken),
            ["averageProcessingTime"] = await query.Select(r => r.ProcessingTimeMs).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["totalRecommendationItems"] = await query.SumAsync(r => r.TotalRecommendations, cancellationToken),
            ["recommendationTypeDistribution"] = await query.GroupBy(r => r.RecommendationType)
                .Select(g => new { Type = g.Key.ToString(), Count = g.Count() })
                .ToDictionaryAsync(x => x.Type, x => (object)x.Count, cancellationToken)
        };

        return stats;
    }

    /// <summary>
    /// Get user recommendation statistics
    /// </summary>
    public async Task<Dictionary<string, object>> GetUserRecommendationStatsAsync(string aspNetUserId, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        // Since UserPreferences navigation property no longer exists, return general statistics
        var query = _context.SemanticRecommendationResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var stats = new Dictionary<string, object>
        {
            ["userRecommendations"] = await query.CountAsync(cancellationToken),
            ["averageConfidenceScore"] = await query.Select(r => r.ConfidenceScore).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["personalizedRecommendations"] = await query.CountAsync(r => r.RecommendationType == RecommendationType.Personalized, cancellationToken),
            ["mostRecentRecommendation"] = await query.OrderByDescending(r => r.CreatedAt).Select(r => r.CreatedAt).FirstOrDefaultAsync(cancellationToken),
            ["totalRecommendationItems"] = await query.SumAsync(r => r.TotalRecommendations, cancellationToken)
        };

        return stats;
    }

    /// <summary>
    /// Search recommendation results
    /// </summary>
    public async Task<List<SemanticRecommendationResult>> SearchAsync(
        string? searchTerm = null,
        List<string>? recommendationTypes = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minConfidence = null,
        string? context = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticRecommendationResults
            .Include(r => r.RecommendationItems)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(r => (r.Explanation != null && r.Explanation.Contains(searchTerm)) ||
                                   r.AnalysisId.Contains(searchTerm) ||
                                   r.RecommendationItems.Any(i =>
                                       (i.BoatListing != null && ((i.BoatListing.Boat.Make ?? "").Contains(searchTerm) || (i.BoatListing.Boat.Model ?? "").Contains(searchTerm))) ||
                                       (i.BoatDataJson != null && i.BoatDataJson.Contains(searchTerm))));
        }

        if (recommendationTypes?.Any() == true)
        {
            var enumValues = recommendationTypes
                .Where(t => Enum.TryParse<RecommendationType>(t, true, out _))
                .Select(t => Enum.Parse<RecommendationType>(t, true))
                .ToList();
            query = query.Where(r => enumValues.Contains(r.RecommendationType));
        }

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);
        if (minConfidence.HasValue)
            query = query.Where(r => r.ConfidenceScore >= minConfidence.Value);
        if (!string.IsNullOrEmpty(context))
            query = query.Where(r => r.RecommendationContext.Contains(context));

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Get recommendation type distribution
    /// </summary>
    public async Task<Dictionary<string, int>> GetRecommendationTypeDistributionAsync(CancellationToken cancellationToken = default)
    {
        return await _context.SemanticRecommendationResults
            .GroupBy(r => r.RecommendationType)
            .Select(g => new { Type = g.Key.ToString(), Count = g.Count() })
            .ToDictionaryAsync(x => x.Type, x => x.Count, cancellationToken);
    }

    /// <summary>
    /// Get recommendation effectiveness metrics
    /// </summary>
    public async Task<Dictionary<string, decimal>> GetEffectivenessMetricsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.SemanticRecommendationResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var metrics = new Dictionary<string, decimal>
        {
            ["averageConfidenceScore"] = await query.Select(r => r.ConfidenceScore).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["successRate"] = query.Any() ? (decimal)await query.CountAsync(r => r.Success, cancellationToken) / await query.CountAsync(cancellationToken) : 0m,
            ["averageRecommendationsPerResult"] = await query.Select(r => (decimal)r.TotalRecommendations).DefaultIfEmpty().AverageAsync(cancellationToken),
            ["personalizedRecommendationRate"] = query.Any() ? (decimal)await query.CountAsync(r => r.RecommendationType == RecommendationType.Personalized, cancellationToken) / await query.CountAsync(cancellationToken) : 0m
        };

        return metrics;
    }

    /// <summary>
    /// Delete old recommendation results beyond retention period
    /// </summary>
    public async Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var oldResults = _context.SemanticRecommendationResults
            .Where(r => r.CreatedAt < cutoffDate);

        var count = await oldResults.CountAsync(cancellationToken);
        _context.SemanticRecommendationResults.RemoveRange(oldResults);
        await _context.SaveChangesAsync(cancellationToken);

        return count;
    }
}
