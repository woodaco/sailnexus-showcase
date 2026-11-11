using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Read-side of the extraction-review moderation surface. Used by the
/// moderation UI / admin controllers to list pending reviews, page through
/// reviews, and pull a single review by id or by source-capture id.
/// </summary>
public interface IExtractionReviewReader
{
    Task<PagedResult<ExtractionReviewListItemDto>> GetPendingReviewsAsync(ExtractionReviewFilterRequest filter);
    Task<PagedResult<ExtractionReviewListItemDto>> GetReviewsAsync(ExtractionReviewFilterRequest filter);
    Task<ExtractionReviewDto?> GetReviewByIdAsync(int id);
    Task<ExtractionReviewDto?> GetReviewByCaptureIdAsync(int captureId);
}
