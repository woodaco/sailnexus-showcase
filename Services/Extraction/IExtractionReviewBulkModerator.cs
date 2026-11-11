namespace SailNexus.Services.Extraction;

/// <summary>
/// Bulk moderation actions (approve / reject many reviews in one shot).
/// Kept separate from <see cref="IExtractionReviewModerator"/> because the
/// bulk flows have meaningfully different transactional + background-job
/// shapes (single save across N reviews + fan-out enrichment jobs).
/// </summary>
public interface IExtractionReviewBulkModerator
{
    /// <summary>
    /// Bulk approve multiple extractions. When <paramref name="promoteToFixtures"/>
    /// is true, each resulting listing is also promoted into the fixture library
    /// (same guard rails as single approve).
    /// </summary>
    Task<int> BulkApproveAsync(List<int> reviewIds, int userId, string? notes, bool promoteToFixtures = false);

    /// <summary>
    /// Bulk reject multiple extractions.
    /// </summary>
    Task<int> BulkRejectAsync(List<int> reviewIds, int userId, string notes);
}
