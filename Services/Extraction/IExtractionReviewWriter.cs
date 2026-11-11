using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Write-side of the extraction-review lifecycle: review creation and the
/// auto-approval decision/processing path. Used by the Python scraper
/// callback pipeline (when extraction completes) and by
/// <see cref="Managers.Concrete.ExtractionReviewManager.ProcessAutoApprovalAsync"/>.
/// </summary>
public interface IExtractionReviewWriter
{
    Task<ExtractionReviewDto> CreateReviewAsync(int extractionCaptureId, double qualityScore, string qualityLevel, string? flaggedFieldsJson = null);

    /// <summary>
    /// Determine if extraction should auto-approve based on quality and configuration.
    /// </summary>
    Task<(bool ShouldAutoApprove, string Reason)> ShouldAutoApproveAsync(int extractionCaptureId);

    Task<ExtractionReviewDto?> ProcessAutoApprovalAsync(int extractionCaptureId, double qualityScore, string qualityLevel, string? flaggedFieldsJson = null);
}
