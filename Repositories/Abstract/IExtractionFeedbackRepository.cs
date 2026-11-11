using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Extraction;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for extraction feedback data access following IDesign methodology.
/// Services should use this repository for data access rather than DbContext directly.
/// </summary>
public interface IExtractionFeedbackRepository
{
    /// <summary>
    /// Get feedback by extraction review ID
    /// </summary>
    Task<ExtractionFeedback?> GetByReviewIdAsync(int reviewId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Count feedback records matching a specific pattern hash
    /// </summary>
    Task<int> CountByPatternHashAsync(string patternHash, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bulk update SimilarPatternCount and PatternConfidence for all feedback with matching pattern hash
    /// </summary>
    Task UpdateSimilarPatternCountsAsync(string patternHash, int count, double confidence);

    /// <summary>
    /// Get feedback for a domain grouped by pattern, filtered to unprocessed rules with minimum count
    /// </summary>
    Task<List<FeedbackPatternGroup>> GetUnprocessedPatternGroupsAsync(string domain, int minPatternCount, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get feedback statistics, optionally filtered by date
    /// </summary>
    Task<ExtractionFeedbackStatistics> GetStatisticsAsync(DateTime? since = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get count of active extraction rules
    /// </summary>
    Task<int> GetActiveRulesCountAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Add a feedback entity to the change tracker (does not save)
    /// </summary>
    void Add(ExtractionFeedback feedback);

    /// <summary>
    /// Save all pending changes
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Represents a group of feedback records sharing the same pattern
/// </summary>
public class FeedbackPatternGroup
{
    public string PatternHash { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int Count { get; set; }
    public List<ExtractionFeedback> Feedbacks { get; set; } = new();
}
