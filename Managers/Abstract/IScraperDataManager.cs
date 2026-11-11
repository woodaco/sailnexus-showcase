using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract;

public interface IScraperDataManager
{
    // Export operations
    Task<List<ScraperConfiguration>> GetScraperConfigurationsForExportAsync(List<int>? scraperIds = null, CancellationToken cancellationToken = default);
    Task<byte[]> ExportScraperRunsToExcelAsync(int? scraperId = null, DateTime? startDate = null, DateTime? endDate = null, CancellationToken cancellationToken = default);
    Task<byte[]> ExportPerformanceReportToPdfAsync(int days = 30, CancellationToken cancellationToken = default);

    // Import operations
    Task<ScraperImportResultDto> ImportScraperConfigurationsFromFileAsync(byte[] fileContent, bool overwriteExisting, string userId, CancellationToken cancellationToken = default);
    Task<ScraperImportResultDto> ImportScraperConfigurationsAsync(ScraperConfigurationImportRequest request, string userId, CancellationToken cancellationToken = default);

    // Templates
    List<ScraperTemplateDto> GetScraperTemplates();

    // Activity Logs
    /// <summary>
    /// Get queryable for activity logs to allow filtering in controller
    /// </summary>
    IQueryable<ScraperActivityLog> GetActivityLogsQuery();
}
