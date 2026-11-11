using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IExtractionReviewManager
{
    Task<PagedResult<ExtractionReviewListItemDto>> GetPendingReviewsAsync(ExtractionReviewFilterRequest filter);

    Task<PagedResult<ExtractionReviewListItemDto>> GetReviewsAsync(ExtractionReviewFilterRequest filter);

    Task<ExtractionReviewDto?> GetReviewByIdAsync(int id);

    Task<ExtractionReviewDto?> GetReviewByCaptureIdAsync(int captureId);

    Task<ExtractionReviewDto> ApproveAsync(int id, int userId, ApproveExtractionRequest request, CancellationToken cancellationToken = default);

    Task<ExtractionReviewDto> RejectAsync(int id, int userId, RejectExtractionRequest request, CancellationToken cancellationToken = default);

    Task<ExtractionReviewDto> EditFieldsAsync(int id, int userId, EditExtractionRequest request);

    Task<int> BulkApproveAsync(List<int> reviewIds, int userId, string? notes, bool promoteToFixtures = false);

    Task<int> BulkRejectAsync(List<int> reviewIds, int userId, string notes);

    Task<ExtractionReviewStatsDto> GetStatsAsync(DateTime? fromDate, CancellationToken cancellationToken = default);

    Task<LearnedRulesResponse> GetLearnedRulesForDomainAsync(string domain, CancellationToken cancellationToken = default);

    Task<ExtractionReviewDto?> ProcessAutoApprovalAsync(
        int extractionCaptureId,
        double qualityScore,
        string qualityLevel,
        string? flaggedFieldsJson);

    Task<DomReplayCaptureDto?> GetDomReplayCaptureAsync(int captureId);

    /// <summary>Resolves the internal application user ID from an ASP.NET Identity ID.</summary>
    Task<int?> GetCurrentUserIdAsync(string? aspNetUserId, CancellationToken cancellationToken = default);
}
