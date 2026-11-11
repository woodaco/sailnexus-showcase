using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;

namespace SailNexus.Services.Extraction;

public interface IExtractionPipelineCaptureService
{
    Task<ExtractionPipelineCaptureDto?> GetByIdAsync(int id);
    Task<PagedResult<ExtractionPipelineCaptureListDto>> GetFilteredAsync(ExtractionCaptureFilterRequest filter);
    Task<List<ExtractionPipelineCaptureListDto>> GetByScraperRunIdAsync(int scraperRunId);
    Task<ExtractionPipelineCaptureDto?> CreateFromRequestAsync(CreateExtractionPipelineCaptureRequest request);
    Task<ExtractionCaptureStatsDto> GetStatsAsync(DateTime? fromDate = null);
    Task<ExtractionCaptureComparisonDto?> CompareCaptures(int captureId1, int captureId2);
    Task<ExtractionPipelineStepDto?> GetStepDetailAsync(int captureId, int stepNumber);
    Task DeleteAsync(int id);
    Task<int> BulkDeleteAsync(ExtractionCaptureFilterRequest filter, int maxCount = 1000);
    Task<int> CleanupEmptyCapturesAsync();
}
