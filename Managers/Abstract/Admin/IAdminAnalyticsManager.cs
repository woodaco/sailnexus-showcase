using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;

namespace SailNexus.Managers.Abstract.Admin;

/// <summary>
/// Read-only analytics aggregation for the admin dashboard. Composes
/// scraper-run history, listing counts, and engine-derived data-quality
/// signals into the DTO shapes the admin SPA consumes.
///
/// All methods are pure reads — no mutations, no audit-trail writes.
/// Sole caller: <see cref="SailNexus.Controllers.Admin.AdminAnalyticsController"/>.
/// </summary>
public interface IAdminAnalyticsManager
{
    /// <summary>
    /// Top-of-dashboard summary card — totals, success rate, system-health
    /// rollup, and headline data-quality score.
    /// </summary>
    Task<AdminAnalyticsOverview> GetOverviewAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Per-scraper rollup (response time / throughput / error rate) for the
    /// admin "Scrapers" table.
    /// </summary>
    Task<List<ScraperAnalyticsDto>> GetScraperStatisticsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Data-quality breakdown — missing-field counts, duplicates, weighted
    /// quality score, and top-issue list.
    /// </summary>
    Task<DataQualityAnalyticsDto> GetDataQualityAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// System-wide performance metrics (response time, throughput, error
    /// rate, uptime) plus per-scraper rollup. Includes live process stats.
    /// </summary>
    Task<PerformanceMetrics> GetPerformanceMetricsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Hourly + daily performance data for a single scraper, used by the
    /// per-scraper detail chart.
    /// </summary>
    /// <param name="scraperId">Scraper configuration ID.</param>
    /// <param name="hours">Number of hours to look back.</param>
    Task<ScraperPerformanceData> GetScraperPerformanceAsync(int scraperId, int hours, CancellationToken cancellationToken = default);

    /// <summary>
    /// 7-day items-processed volume bucketed by day (for DataVolumeChart).
    /// </summary>
    Task<VolumeStatsDto> GetVolumeStatsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Paged scraper-run history for a recent window. Replaces the
    /// pre-T-0276 unbounded list endpoint; pageSize is clamped server-side.
    /// </summary>
    /// <param name="days">Number of days to look back.</param>
    /// <param name="page">1-based page index.</param>
    /// <param name="pageSize">Page size (clamped).</param>
    Task<PagedResult<ScraperRunSummaryDto>> GetAllScraperRunsAsync(
        int days, int page, int pageSize, CancellationToken cancellationToken = default);
}
