using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Repository interface for extraction review data access following IDesign methodology.
/// Services should use this repository for data access rather than DbContext directly.
/// </summary>
public interface IExtractionReviewRepository
{
    /// <summary>
    /// Get a review by ID with related entities
    /// </summary>
    Task<ExtractionReview?> GetByIdAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a review by ID with BoatListing and ExtractionCapture
    /// </summary>
    Task<ExtractionReview?> GetByIdWithRelationsAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get a review by extraction capture ID
    /// </summary>
    Task<ExtractionReview?> GetByCaptureIdAsync(int captureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get paginated reviews with filters
    /// </summary>
    Task<(List<ExtractionReview> Items, int TotalCount)> GetFilteredAsync(
        ReviewStatus? status = null,
        string? qualityLevel = null,
        string? domain = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        string? sortBy = "CreatedAt",
        bool sortDescending = true, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get reviews by IDs with related entities for bulk operations
    /// </summary>
    Task<List<ExtractionReview>> GetByIdsWithRelationsAsync(IEnumerable<int> ids, ReviewStatus? status = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Create a new review
    /// </summary>
    Task<ExtractionReview> CreateAsync(ExtractionReview review, CancellationToken cancellationToken = default);

    /// <summary>
    /// Update an existing review
    /// </summary>
    Task UpdateAsync(ExtractionReview review, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get extraction capture by ID with scraper configuration
    /// </summary>
    Task<ExtractionPipelineCapture?> GetExtractionCaptureWithConfigAsync(int captureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get review statistics
    /// </summary>
    Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get IDs of rejected reviews that haven't had feedback processed yet, ordered by review date
    /// </summary>
    Task<List<int>> GetUnprocessedRejectedReviewIdsAsync(int batchSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Save all pending changes
    /// </summary>
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}
