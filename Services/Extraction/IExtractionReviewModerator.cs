using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Single-review moderation actions: approve, reject, and pre-approval
/// field edits. Bulk variants live on <see cref="IExtractionReviewBulkModerator"/>.
/// </summary>
public interface IExtractionReviewModerator
{
    Task<ExtractionReviewDto> ApproveAsync(int reviewId, int userId, ApproveExtractionRequest request);

    Task<ExtractionReviewDto> RejectAsync(int reviewId, int userId, RejectExtractionRequest request);

    /// <summary>
    /// Edit fields before approval.
    /// </summary>
    Task<ExtractionReviewDto> EditFieldsAsync(int reviewId, int userId, EditExtractionRequest request);
}
