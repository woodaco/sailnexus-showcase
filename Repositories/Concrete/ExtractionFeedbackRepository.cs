using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Extraction;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for extraction feedback data access following IDesign methodology.
/// </summary>
public class ExtractionFeedbackRepository : IExtractionFeedbackRepository
{
    private readonly SailboatNexusContext _context;

    public ExtractionFeedbackRepository(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<ExtractionFeedback?> GetByReviewIdAsync(int reviewId, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionFeedbacks
            .FirstOrDefaultAsync(f => f.ExtractionReviewId == reviewId, cancellationToken);
    }

    public async Task<int> CountByPatternHashAsync(string patternHash, CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionFeedbacks
            .CountAsync(f => f.PatternHash == patternHash, cancellationToken);
    }

    public async Task UpdateSimilarPatternCountsAsync(string patternHash, int count, double confidence)
    {
        await _context.ExtractionFeedbacks
            .Where(f => f.PatternHash == patternHash)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.SimilarPatternCount, count)
                .SetProperty(f => f.PatternConfidence, confidence));
    }

    public async Task<List<FeedbackPatternGroup>> GetUnprocessedPatternGroupsAsync(string domain, int minPatternCount, CancellationToken cancellationToken = default)
    {
        // EF Core cannot translate GroupBy with ToList() of entities in a single query,
        // so we first get the qualifying pattern hashes, then load the feedback for each
        var qualifyingPatterns = await _context.ExtractionFeedbacks
            .Where(f => f.Domain == domain && !f.RulesUpdated)
            .GroupBy(f => new { f.PatternHash, f.RejectionCategory })
            .Where(g => g.Count() >= minPatternCount)
            .Select(g => new
            {
                g.Key.PatternHash,
                g.Key.RejectionCategory,
                Count = g.Count()
            })
            .ToListAsync(cancellationToken);

        var result = new List<FeedbackPatternGroup>();

        foreach (var pattern in qualifyingPatterns)
        {
            var feedbacks = await _context.ExtractionFeedbacks
                .Where(f => f.Domain == domain && !f.RulesUpdated
                    && f.PatternHash == pattern.PatternHash
                    && f.RejectionCategory == pattern.RejectionCategory)
                .ToListAsync(cancellationToken);

            result.Add(new FeedbackPatternGroup
            {
                PatternHash = pattern.PatternHash,
                Category = pattern.RejectionCategory,
                Count = pattern.Count,
                Feedbacks = feedbacks
            });
        }

        return result;
    }

    public async Task<ExtractionFeedbackStatistics> GetStatisticsAsync(DateTime? since = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ExtractionFeedbacks.AsQueryable();
        if (since.HasValue)
            query = query.Where(f => f.CreatedAt >= since.Value);

        var stats = await query
            .GroupBy(f => 1)
            .Select(g => new ExtractionFeedbackStatistics
            {
                TotalFeedbacks = g.Count(),
                ProcessedFeedbacks = g.Count(f => f.LearningProcessed),
                RulesGeneratedFeedbacks = g.Count(f => f.RulesUpdated),
                AverageQualityScore = g.Average(f => f.QualityScore),
                UniqueDomainsAffected = g.Select(f => f.Domain).Distinct().Count()
            })
            .FirstOrDefaultAsync(cancellationToken) ?? new ExtractionFeedbackStatistics();

        // Get category breakdown
        stats.ByCategory = await query
            .GroupBy(f => f.RejectionCategory)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        // Get domain breakdown
        stats.ByDomain = await query
            .GroupBy(f => f.Domain)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);

        return stats;
    }

    public async Task<int> GetActiveRulesCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ExtractionRules
            .CountAsync(r => r.IsActive, cancellationToken);
    }

    public void Add(ExtractionFeedback feedback)
    {
        _context.ExtractionFeedbacks.Add(feedback);
    }

    public async Task SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        await _context.SaveChangesAsync(cancellationToken);
    }
}
