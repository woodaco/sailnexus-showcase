using SailNexus.Models.Analytics;
using SailNexus.Models.Auth;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IAdminRepository : IGenericRepository<AdminAudit>
{
    Task<List<ScraperConfiguration>> GetAllScraperConfigurationsAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetAllScraperRunsAsync(CancellationToken cancellationToken = default);
    Task<int> GetOpenDataQualityIssuesAsync(CancellationToken cancellationToken = default);
    Task<List<DataQualityIssue>> GetDataQualityIssuesAsync(CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetListingsForDuplicateCheckAsync(CancellationToken cancellationToken = default);
    Task<int> GetListingCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetMissingPriceCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetMissingImageCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetMissingDescriptionCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetMissingLocationCountAsync(CancellationToken cancellationToken = default);
    Task<List<DataQualityMetric>> GetDataQualityMetricsAsync(CancellationToken cancellationToken = default);
    Task<List<AdminAudit>> GetAuditLogsAsync(int skip, int take, CancellationToken cancellationToken = default);
    Task<List<AdminAudit>> GetAuditLogsAsync(int page, int limit, string? action, string? userId, string? entityType, DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default);
    Task<int> GetAuditLogCountAsync(string? action, string? userId, string? entityType, DateTime? startDate, DateTime? endDate, string? search, CancellationToken cancellationToken = default);
    Task<List<AdminAudit>> GetAuditLogsForStatisticsAsync(DateTime startDate, CancellationToken cancellationToken = default);
    Task<List<AdminAudit>> GetAuditLogsForExportAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<List<AdminAudit>> GetAuditLogsForExportAsync(string? action, string? userId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<int> DeleteOldAuditLogsAsync(DateTime cutoffDate, CancellationToken cancellationToken = default);
    Task<AdminAudit> CreateAuditLogAsync(AdminAudit auditLog, CancellationToken cancellationToken = default);
    Task<List<ApplicationUser>> GetAllUsersAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, object>> GetSystemStatsAsync(CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetRecentScraperRunsAsync(int hours = 24, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetScraperRunsForPeriodAsync(int scraperId, DateTime start, DateTime end, CancellationToken cancellationToken = default);
    Task<List<ScraperRun>> GetAllScraperRunsForPeriodAsync(DateTime start, DateTime end, CancellationToken cancellationToken = default);
    Task<(List<ScraperRun> Items, int TotalCount)> GetAllScraperRunsForPeriodPagedAsync(
        DateTime start, DateTime end, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<bool> PerformSystemMaintenanceAsync(CancellationToken cancellationToken = default);
    Task<List<object>> GetListingsBySourceStatsAsync(CancellationToken cancellationToken = default);
    Task DeleteOldAuditLogsAsync(int daysToKeep, CancellationToken cancellationToken = default);
    Task<List<BoatListing>> GetListingsForPeriodAsync(DateTime startDate, DateTime endDate, string? sourceFilter, CancellationToken cancellationToken = default);
}
