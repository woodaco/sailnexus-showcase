using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IExtractionPipelineCaptureRepository
{
    Task<ExtractionPipelineCapture?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<ExtractionPipelineCapture?> GetByIdWithStepsAsync(int id, CancellationToken cancellationToken = default);
    Task<ExtractionPipelineCapture?> GetByScraperRunIdAndUrlAsync(int? scraperRunId, string sourceUrl, CancellationToken cancellationToken = default);

    /// <summary>
    /// Most-recent capture for a source URL across runs. Used to attach a
    /// DOM-replay envelope that arrives separately from its pipeline capture
    /// when the stream carries no .NET-side row id to correlate against.
    /// </summary>
    Task<ExtractionPipelineCapture?> GetMostRecentBySourceUrlAsync(string sourceUrl, CancellationToken cancellationToken = default);
    Task<List<ExtractionPipelineCapture>> GetByScraperRunIdAsync(int scraperRunId, CancellationToken cancellationToken = default);
    Task<List<ExtractionPipelineCapture>> GetByScraperConfigurationIdAsync(int scraperConfigurationId, int limit = 100, CancellationToken cancellationToken = default);
    Task<(List<ExtractionPipelineCapture> Items, int TotalCount)> GetFilteredAsync(
        int? scraperRunId = null,
        int? scraperConfigurationId = null,
        string? domain = null,
        bool? extractionSuccess = null,
        string? qualityLevel = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        int page = 1,
        int pageSize = 20,
        string? sortBy = "CapturedAt",
        bool sortDescending = true, CancellationToken cancellationToken = default);
    Task<ExtractionPipelineCapture> CreateAsync(ExtractionPipelineCapture capture, CancellationToken cancellationToken = default);
    Task<ExtractionPipelineCapture> UpdateAsync(ExtractionPipelineCapture capture, CancellationToken cancellationToken = default);
    Task DeleteAsync(int id, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetCaptureCountByDomainAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetCaptureCountByQualityLevelAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetFailureCountByStageAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<int> GetTotalCaptureCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<int> GetSuccessfulCaptureCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<double> GetAverageQualityScoreAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<double> GetAverageDurationMsAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);
    Task<int> GetCaptureCountLast24HoursAsync(CancellationToken cancellationToken = default);
    Task<int> GetCaptureCountLastWeekAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetRepairMethodsUsedCountAsync(DateTime? fromDate = null, CancellationToken cancellationToken = default);

    // Cleanup methods
    Task<int> DeleteEmptyCapturesAsync(CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Mark an extraction capture as having visual capture data
    /// </summary>
    Task MarkHasVisualCaptureAsync(int extractionCaptureId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Bulk delete captures by their IDs using ExecuteDeleteAsync
    /// </summary>
    Task<int> BulkDeleteByIdsAsync(List<int> ids, CancellationToken cancellationToken = default);

    /// <summary>
    /// Remove all pipeline steps for a given capture (explicit deletion to avoid orphans)
    /// </summary>
    Task RemoveStepsAsync(ICollection<ExtractionPipelineStep> steps, CancellationToken cancellationToken = default);
}
