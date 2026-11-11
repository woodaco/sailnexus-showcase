using System.Diagnostics;
using SailNexus.DTOs.Analytics;
using SailNexus.Monitoring;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using ModelScraperStatus = SailNexus.Models.Scrapers.ScraperStatus;

namespace SailNexus.Managers.Concrete.Admin;

/// <summary>
/// Read-only analytics aggregation for the admin dashboard. Splits out of
/// the legacy <c>AdminManager</c> god-class (see T-0688) — every method is
/// a pure read backed by <see cref="IAdminRepository"/> + the data-quality
/// engine. No mutations, no audit-trail writes.
/// </summary>
public sealed class AdminAnalyticsManager : IAdminAnalyticsManager
{
    private readonly IAdminRepository _adminRepository;
    private readonly IDataQualityEngine _dataQualityEngine;
    private readonly IDiskHealthProbe _diskHealthProbe;
    private readonly ILogger<AdminAnalyticsManager> _logger;

    public AdminAnalyticsManager(
        IAdminRepository adminRepository,
        IDataQualityEngine dataQualityEngine,
        IDiskHealthProbe diskHealthProbe,
        ILogger<AdminAnalyticsManager> logger)
    {
        _adminRepository = adminRepository;
        _dataQualityEngine = dataQualityEngine;
        _diskHealthProbe = diskHealthProbe;
        _logger = logger;
    }

    public async Task<AdminAnalyticsOverview> GetOverviewAsync(CancellationToken cancellationToken = default)
    {
        var scrapers = await _adminRepository.GetAllScraperConfigurationsAsync();
        if (scrapers == null || !scrapers.Any())
        {
            _logger.LogInformation("No scraper configurations found - returning default overview");
            return new AdminAnalyticsOverview
            {
                TotalScrapers = 0,
                ActiveScrapers = 0,
                TotalRuns = 0,
                SuccessRate = 0,
                TotalItemsToday = 0,
                RecentErrors = 0,
                SystemHealth = "unknown",
                Uptime = 100,
                DataQualityScore = 0
            };
        }

        var activeScrapers = scrapers.Count(s => s.IsActive);

        var allRuns = await _adminRepository.GetAllScraperRunsAsync() ?? new List<ScraperRun>();
        var totalRuns = allRuns.Count;
        var successfulRuns = allRuns.Count(r => r.Status == ScraperRunStatus.Completed);
        var successRate = totalRuns > 0 ? (double)successfulRuns / totalRuns * 100 : 0;

        var today = DateTime.UtcNow.Date;
        var runsToday = allRuns.Where(r => r.StartTime >= today).ToList();
        var totalItemsToday = runsToday.Sum(r => r.ItemsProcessed > 0 ? r.ItemsProcessed : r.ItemsFound);

        var yesterday = DateTime.UtcNow.AddDays(-1);
        var recentErrors = allRuns.Count(r => r.StartTime >= yesterday && r.Status == ScraperRunStatus.Failed);

        var totalListings = await _adminRepository.GetListingCountAsync();
        var newListingsToday = runsToday.Sum(r => r.ItemsFound);

        var dataQualityScore = await CalculateDataQualityScoreAsync(totalListings);

        var systemHealth = DetermineSystemHealth(successRate, recentErrors, activeScrapers, scrapers.Count);

        var recentRuns = allRuns.Where(r => r.StartTime >= yesterday).ToList();
        var recentSuccessRate = recentRuns.Count > 0
            ? (double)recentRuns.Count(r => r.Status == ScraperRunStatus.Completed) / recentRuns.Count * 100
            : 100;

        var runningScrapers = scrapers.Count(s => s.Status == ModelScraperStatus.Running);
        var totalItemsProcessed = allRuns.Sum(r => r.ItemsProcessed);

        var completedRuns = allRuns.Where(r => r.Status == ScraperRunStatus.Completed && r.Duration.HasValue).ToList();
        var avgResponseTime = completedRuns.Any()
            ? completedRuns.Average(r => r.Duration!.Value.TotalSeconds)
            : 0;

        var yesterdayStart = DateTime.UtcNow.Date.AddDays(-1);
        var yesterdayEnd = DateTime.UtcNow.Date;
        var itemsYesterday = allRuns
            .Where(r => r.StartTime >= yesterdayStart && r.StartTime < yesterdayEnd)
            .Sum(r => r.ItemsProcessed);

        var lastWeek = DateTime.UtcNow.AddDays(-7);
        var lastWeekRuns = allRuns.Where(r => r.StartTime >= lastWeek).ToList();
        var successRateLastWeek = lastWeekRuns.Count > 0
            ? (double)lastWeekRuns.Count(r => r.Status == ScraperRunStatus.Completed) / lastWeekRuns.Count * 100
            : 0;

        var lastHour = DateTime.UtcNow.AddHours(-1);
        var alertsLastHour = allRuns.Count(r => r.StartTime >= lastHour && r.Status == ScraperRunStatus.Failed);

        return new AdminAnalyticsOverview
        {
            TotalScrapers = scrapers.Count,
            ActiveScrapers = activeScrapers,
            TotalRuns = totalRuns,
            SuccessfulRuns = successfulRuns,
            SuccessRate = Math.Round(successRate, 1),
            TotalItemsToday = totalItemsToday,
            ItemsThisWeek = lastWeekRuns.Sum(r => r.ItemsProcessed > 0 ? r.ItemsProcessed : r.ItemsFound),
            RecentErrors = recentErrors,
            TotalListings = totalListings,
            NewListingsToday = newListingsToday,
            SystemHealth = systemHealth,
            Uptime = Math.Round(recentSuccessRate, 1),
            DataQualityScore = dataQualityScore,
            TotalItemsProcessed = totalItemsProcessed,
            AvgResponseTimeSeconds = Math.Round(avgResponseTime, 1),
            RunningScrapers = runningScrapers,
            ItemsYesterday = itemsYesterday,
            SuccessRateLastWeek = Math.Round(successRateLastWeek, 1),
            AlertsLastHour = alertsLastHour
        };
    }

    public async Task<List<ScraperAnalyticsDto>> GetScraperStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var scrapers = await _adminRepository.GetAllScraperConfigurationsAsync();
        if (scrapers == null || !scrapers.Any())
        {
        _logger.LogInformation("No scraper configurations found - returning empty list");
        return new List<ScraperAnalyticsDto>();
        }

        var allRuns = await _adminRepository.GetAllScraperRunsAsync() ?? new List<ScraperRun>();

        return scrapers.Select(s =>
        {
        var scraperRuns = allRuns.Where(r => r.ScraperConfigurationId == s.Id).ToList();
        var recentRuns = scraperRuns.Where(r => r.StartTime >= DateTime.Today.AddDays(-7)).ToList();
        var totalRuns = scraperRuns.Count();
        var successfulRuns = scraperRuns.Count(r => r.Status == ScraperRunStatus.Completed);
        var failedRuns = totalRuns - successfulRuns;
        var totalItems = scraperRuns.Sum(r => r.ItemsFound);

        var avgResponseTime = recentRuns.Any() && recentRuns.Any(r => r.Duration.HasValue) ?
            recentRuns.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalSeconds) : 0;

        var throughput = recentRuns.Any() ?
            recentRuns.Sum(r => r.ItemsFound) / Math.Max(1, recentRuns.Count()) : 0;

        return new ScraperAnalyticsDto
        {
            ScraperConfigurationId = s.Id,
            ScraperName = s.Name ?? "Unknown",
            Status = s.IsActive ? "Active" : "Inactive",
            ResponseTime = Math.Round(avgResponseTime, 1),
            Throughput = throughput,
            ErrorRate = totalRuns > 0 ? Math.Round((double)failedRuns / totalRuns * 100, 1) : 0,
            TotalRuns = totalRuns,
            SuccessfulRuns = successfulRuns,
            FailedRuns = failedRuns,
            TotalItemsScraped = totalItems,
            LastRun = scraperRuns.MaxBy(r => r.StartTime)?.EndTime,
            NextRun = s.NextRun
        };
        }).ToList();
    }

    public async Task<DataQualityAnalyticsDto> GetDataQualityAsync(CancellationToken cancellationToken = default)
    {
        var totalListings = await _adminRepository.GetListingCountAsync();

        var allIssues = await _adminRepository.GetDataQualityIssuesAsync() ?? new List<Models.DataQuality.DataQualityIssue>();

        var issueGroups = allIssues
            .GroupBy(i => i.IssueType ?? "Unknown")
            .ToDictionary(g => g.Key, g => g.Count());

        // IDesign: Fetch data in Manager, pass to pure Engine for business logic
        var allListingsForQuality = await _adminRepository.GetListingsForDuplicateCheckAsync() ?? new List<BoatListing>();
        var missingPriceCount = _dataQualityEngine.CalculateMissingPriceCount(allListingsForQuality);
        var missingImagesCount = _dataQualityEngine.CalculateMissingImagesCount(allListingsForQuality);
        var missingDescriptionCount = _dataQualityEngine.CalculateMissingDescriptionCount(allListingsForQuality);
        var missingLocationCount = _dataQualityEngine.CalculateMissingLocationCount(allListingsForQuality);

        var duplicatesCount = _dataQualityEngine.CalculateDuplicateListings(allListingsForQuality);

        var totalCalculatedIssues = missingPriceCount + missingImagesCount + missingDescriptionCount + missingLocationCount + duplicatesCount;
        var totalDbIssues = allIssues.Count;
        var totalIssues = Math.Max(totalCalculatedIssues, totalDbIssues);

        var issuesExcludingDuplicates = missingPriceCount + missingImagesCount + missingDescriptionCount + missingLocationCount;
        var incompleteRecordCount = Math.Min(issuesExcludingDuplicates, totalListings);
        var validRecords = totalListings - incompleteRecordCount;

        var issueSummaries = new List<DataQualityIssueSummary>
        {
            new() {
                Type = "Missing Price",
                Count = Math.Max(missingPriceCount, issueGroups.GetValueOrDefault("Missing Price", 0)),
                Severity = "high",
                Description = "Listings without price information"
            },
            new() {
                Type = "Missing Images",
                Count = Math.Max(missingImagesCount, issueGroups.GetValueOrDefault("Missing Images", 0)),
                Severity = "medium",
                Description = "Listings without images"
            },
            new() {
                Type = "Invalid Location",
                Count = Math.Max(missingLocationCount, issueGroups.GetValueOrDefault("Invalid Location", 0)),
                Severity = "high",
                Description = "Listings without location data"
            },
            new() {
                Type = "Missing Description",
                Count = Math.Max(missingDescriptionCount, issueGroups.GetValueOrDefault("Missing Description", 0)),
                Severity = "low",
                Description = "Listings without description"
            },
            new() {
                Type = "Duplicate Listings",
                Count = Math.Max(duplicatesCount, issueGroups.GetValueOrDefault("Duplicate Listings", 0)),
                Severity = "medium",
                Description = "Duplicate listings detected"
            }
        };

        foreach (var dbIssueGroup in issueGroups.Where(g => !issueSummaries.Any(s => s.Type == g.Key)))
        {
            issueSummaries.Add(new DataQualityIssueSummary
            {
                Type = dbIssueGroup.Key,
                Count = dbIssueGroup.Value,
                Severity = "medium",
                Description = $"Issues of type: {dbIssueGroup.Key}"
            });
        }

        var qualityScore = CalculateQualityScoreFromIssues(
            totalListings,
            missingPriceCount,
            missingImagesCount,
            missingDescriptionCount,
            missingLocationCount);

        var totalMissingFields = missingPriceCount + missingImagesCount + missingDescriptionCount + missingLocationCount;
        var dataCompleteness = totalListings > 0
            ? Math.Round((1 - (double)totalMissingFields / (totalListings * 4)) * 100, 1)
            : 0;

        return new DataQualityAnalyticsDto
        {
            TotalRecords = totalListings,
            ValidRecords = Math.Max(0, validRecords),
            IncompleteRecords = incompleteRecordCount,
            DuplicateRecords = issueSummaries.FirstOrDefault(s => s.Type == "Duplicate Listings")?.Count ?? 0,
            OverallScore = qualityScore,
            DataCompleteness = dataCompleteness,
            DataAccuracy = qualityScore,
            DataConsistency = totalListings > 0 ? Math.Round((1 - (double)duplicatesCount / totalListings) * 100, 1) : 100,
            Issues = issueSummaries
                .Where(i => i.Count > 0)
                .OrderByDescending(i => i.Count)
                .ToList()
        };
    }

    public async Task<PerformanceMetrics> GetPerformanceMetricsAsync(CancellationToken cancellationToken = default)
    {
        const int windowDays = 7;
        var end = DateTime.UtcNow;
        var start = end.AddDays(-windowDays);

        var scrapers = await _adminRepository.GetAllScraperConfigurationsAsync() ?? new List<ScraperConfiguration>();
        var runs = await _adminRepository.GetAllScraperRunsForPeriodAsync(start, end, cancellationToken) ?? new List<ScraperRun>();

        var durations = runs
            .Where(r => r.Duration.HasValue)
            .Select(r => r.Duration!.Value.TotalSeconds)
            .OrderBy(d => d)
            .ToList();
        var totalItems = runs.Sum(r => r.ItemsProcessed);
        var totalHours = runs.Sum(r => r.Duration?.TotalHours ?? 0);
        var failedRuns = runs.Count(r => r.Status == ScraperRunStatus.Failed);

        var metrics = new PerformanceMetrics
        {
            Period = $"{windowDays}d",
            AverageRunSeconds = durations.Count > 0 ? Math.Round(durations.Average(), 1) : 0,
            P95RunSeconds = Percentile(durations, 0.95),
            P99RunSeconds = Percentile(durations, 0.99),
            Throughput = totalHours > 0 ? (int)(totalItems / totalHours) : 0,
            ErrorRate = runs.Count > 0 ? Math.Round((double)failedRuns / runs.Count * 100, 1) : 0,
            RunsPerDay = Math.Round((double)runs.Count / windowDays, 1),
            ScraperPerformance = scrapers.Select(s =>
            {
                var scraperRuns = runs.Where(r => r.ScraperConfigurationId == s.Id).ToList();
                var scraperAvgRunSeconds = scraperRuns.Any(r => r.Duration.HasValue)
                    ? scraperRuns.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalSeconds)
                    : 0;
                var scraperItems = scraperRuns.Sum(r => r.ItemsProcessed);
                var scraperHours = scraperRuns.Sum(r => r.Duration?.TotalHours ?? 0);
                var scraperFailed = scraperRuns.Count(r => r.Status == ScraperRunStatus.Failed);
                var scraperErrorRate = scraperRuns.Count > 0
                    ? Math.Round((double)scraperFailed / scraperRuns.Count * 100, 1)
                    : 0;

                string status;
                if (scraperErrorRate < 5) status = "excellent";
                else if (scraperErrorRate < 10) status = "good";
                else if (scraperErrorRate < 20) status = "needs_attention";
                else status = "poor";

                return new ScraperPerformance
                {
                    ScraperConfigurationId = s.Id,
                    Name = s.Name ?? "Unknown",
                    ResponseTime = Math.Round(scraperAvgRunSeconds, 1),
                    Throughput = scraperHours > 0 ? (int)(scraperItems / scraperHours) : 0,
                    ErrorRate = scraperErrorRate,
                    Status = status
                };
            }).ToList()
        };

        PopulateHostStats(metrics);
        return metrics;
    }

    /// <summary>
    /// Point-in-time process / disk samples. A probe failure must not take
    /// the run aggregates down — it logs and leaves the host fields at 0.
    /// </summary>
    private void PopulateHostStats(PerformanceMetrics metrics)
    {
        try
        {
            var process = Process.GetCurrentProcess();
            var uptime = DateTime.UtcNow - process.StartTime.ToUniversalTime();
            var cpuPercent = uptime.TotalSeconds > 0
                ? process.TotalProcessorTime.TotalSeconds / uptime.TotalSeconds * 100 / Environment.ProcessorCount
                : 0;
            var availableBytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
            var memoryPercent = availableBytes > 0 ? (double)process.WorkingSet64 / availableBytes * 100 : 0;
            var disks = _diskHealthProbe.Probe();

            metrics.SystemLoad = Math.Round(Math.Min(cpuPercent, 100), 1);
            metrics.MemoryUsage = Math.Round(Math.Min(memoryPercent, 100), 1);
            metrics.DiskUsage = disks.Count > 0 ? Math.Round(disks.Max(d => d.UsedPercentage), 1) : 0;
            metrics.UptimeSeconds = Math.Round(uptime.TotalSeconds);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Host stats collection failed; returning run aggregates without them");
        }
    }

    private static double Percentile(IReadOnlyList<double> sortedAscending, double percentile)
    {
        if (sortedAscending.Count == 0) return 0;
        var index = (int)Math.Ceiling(percentile * sortedAscending.Count) - 1;
        return Math.Round(sortedAscending[Math.Clamp(index, 0, sortedAscending.Count - 1)], 1);
    }

    public async Task<ScraperPerformanceData> GetScraperPerformanceAsync(int scraperId, int hours, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving performance data for scraper {ScraperId} over {Hours} hours", scraperId, hours);

            var endTime = DateTime.UtcNow;
            var startTime = endTime.AddHours(-hours);

            var runs = await _adminRepository.GetScraperRunsForPeriodAsync(scraperId, startTime, endTime);

            var hourlyData = runs
                .GroupBy(r => r.StartTime.Hour)
                .OrderBy(g => g.Key)
                .Select(g => new HourlyMetric
                {
                    Hour = g.Key,
                    ItemsScraped = g.Sum(r => r.ItemsFound),
                    SuccessRate = g.Any() ? Math.Round((double)g.Count(r => r.Status == ScraperRunStatus.Completed) / g.Count() * 100, 1) : 0,
                    AvgResponseTime = g.Any(r => r.Duration.HasValue) ? Math.Round(g.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalSeconds), 2) : 0,
                    ErrorRate = g.Any() ? Math.Round((double)g.Count(r => r.Status == ScraperRunStatus.Failed) / g.Count() * 100, 1) : 0,
                    RunCount = g.Count()
                })
                .ToList();

            var allHours = Enumerable.Range(0, 24)
                .Select(h => hourlyData.FirstOrDefault(d => d.Hour == h) ?? new HourlyMetric { Hour = h })
                .ToList();

            var dailyData = runs
                .GroupBy(r => r.StartTime.Date)
                .OrderBy(g => g.Key)
                .Select(g => new DailyMetric
                {
                    Date = g.Key,
                    ItemsScraped = g.Sum(r => r.ItemsFound),
                    AvgResponseTime = g.Any(r => r.Duration.HasValue) ? Math.Round(g.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalSeconds), 2) : 0,
                    SuccessRate = g.Any() ? Math.Round((double)g.Count(r => r.Status == ScraperRunStatus.Completed) / g.Count() * 100, 1) : 0,
                    RunCount = g.Count()
                })
                .ToList();

            var summary = new PerformanceSummary
            {
                TotalRuns = runs.Count,
                SuccessfulRuns = runs.Count(r => r.Status == ScraperRunStatus.Completed),
                TotalItems = runs.Sum(r => r.ItemsFound),
                AvgItemsPerRun = runs.Any() ? Math.Round((double)runs.Sum(r => r.ItemsFound) / runs.Count, 1) : 0,
                PeakItems = runs.Any() ? runs.Max(r => r.ItemsFound) : 0,
                AvgResponseTime = runs.Any(r => r.Duration.HasValue) ? Math.Round(runs.Where(r => r.Duration.HasValue).Average(r => r.Duration!.Value.TotalSeconds), 2) : 0
            };

            _logger.LogInformation("Retrieved {RunCount} runs for scraper {ScraperId}", runs.Count, scraperId);

            return new ScraperPerformanceData
            {
                HourlyMetrics = allHours,
                DailyMetrics = dailyData,
                Summary = summary
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scraper performance for {ScraperId}", scraperId);
            throw;
        }
    }

    public async Task<VolumeStatsDto> GetVolumeStatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Retrieving volume statistics for past 7 days");

            var endTime = DateTime.UtcNow;
            var startTime = endTime.AddDays(-7);

            var allRuns = await _adminRepository.GetAllScraperRunsForPeriodAsync(startTime, endTime);

            var dailyVolumes = allRuns
                .GroupBy(r => r.StartTime.Date)
                .OrderBy(g => g.Key)
                .ToDictionary(
                    g => g.Key,
                    g => g.Sum(r => r.ItemsProcessed)
                );

            var labels = new List<string>();
            var data = new List<int>();

            for (int i = 6; i >= 0; i--)
            {
                var date = endTime.Date.AddDays(-i);
                labels.Add(date.ToString("ddd"));
                data.Add(dailyVolumes.TryGetValue(date, out var count) ? count : 0);
            }

            _logger.LogInformation("Successfully retrieved volume statistics: {TotalItems} items over 7 days", data.Sum());

            return new VolumeStatsDto
            {
                Labels = labels,
                Datasets = new List<VolumeDatasetDto>
                {
                    new VolumeDatasetDto
                    {
                        Label = "Items Processed",
                        Data = data,
                        BackgroundColor = "rgba(147, 51, 234, 0.8)"
                    }
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving volume statistics");
            throw;
        }
    }

    public async Task<PagedResult<ScraperRunSummaryDto>> GetAllScraperRunsAsync(
        int days, int page, int pageSize, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation(
                "Retrieving scraper runs page {Page} (size {PageSize}) for past {Days} days",
                page, pageSize, days);

            var endTime = DateTime.UtcNow;
            var startTime = endTime.AddDays(-days);

            var (runs, totalCount) = await _adminRepository
                .GetAllScraperRunsForPeriodPagedAsync(startTime, endTime, page, pageSize);

            var runDtos = runs.Select(r => new ScraperRunSummaryDto
            {
                Id = r.Id,
                ScraperConfigurationId = r.ScraperConfigurationId,
                ScraperName = r.ScraperConfiguration?.Name ?? "Unknown",
                Status = r.Status.ToString(),
                StartTime = r.StartTime,
                EndTime = r.EndTime,
                DurationMinutes = r.Duration?.TotalMinutes,
                ItemsProcessed = r.ItemsProcessed,
                ItemsFound = r.ItemsFound,
                ItemsAdded = r.ItemsAdded,
                ItemsUpdated = r.ItemsUpdated,
                ItemsErrored = r.ItemsErrored
            }).ToList();

            _logger.LogInformation(
                "Retrieved {Count} of {Total} scraper runs", runDtos.Count, totalCount);
            return PagedResult<ScraperRunSummaryDto>.Create(runDtos, totalCount, page, pageSize);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all scraper runs");
            throw;
        }
    }

    private async Task<double> CalculateDataQualityScoreAsync(int totalListings)
    {
        if (totalListings == 0) return 0;

        try
        {
            var qualityMetrics = await _adminRepository.GetDataQualityMetricsAsync() ?? new List<DataQualityMetric>();
            if (qualityMetrics.Any())
            {
                return Math.Round((double)qualityMetrics.Average(m => m.QualityScore), 1);
            }

            // IDesign: Fetch data in Manager, pass to pure Engine for business logic
            var allListings = await _adminRepository.GetListingsForDuplicateCheckAsync() ?? new List<BoatListing>();
            var missingPriceCount = _dataQualityEngine.CalculateMissingPriceCount(allListings);
            var missingImagesCount = _dataQualityEngine.CalculateMissingImagesCount(allListings);
            var missingDescriptionCount = _dataQualityEngine.CalculateMissingDescriptionCount(allListings);
            var missingLocationCount = _dataQualityEngine.CalculateMissingLocationCount(allListings);

            return CalculateQualityScoreFromIssues(
                totalListings,
                missingPriceCount,
                missingImagesCount,
                missingDescriptionCount,
                missingLocationCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating data quality score");
            return 0;
        }
    }

    private static string DetermineSystemHealth(double successRate, int recentErrors, int activeScrapers, int totalScrapers)
    {
        if (activeScrapers == 0 || successRate < 30)
            return "critical";

        if (activeScrapers < totalScrapers / 2 || recentErrors > 10 || successRate < 50)
            return "error";

        if (successRate < 70 || recentErrors > 5)
            return "warning";

        if (successRate < 85 || recentErrors > 2)
            return "degraded";

        return "good";
    }

    private static double CalculateQualityScoreFromIssues(
        int totalListings,
        int missingPriceCount,
        int missingImagesCount,
        int missingDescriptionCount,
        int missingLocationCount)
    {
        if (totalListings == 0) return 0;

        const double priceWeight = 0.35;
        const double imagesWeight = 0.25;
        const double descriptionWeight = 0.20;
        const double locationWeight = 0.20;

        var priceScore = (1 - (double)missingPriceCount / totalListings) * 100;
        var imagesScore = (1 - (double)missingImagesCount / totalListings) * 100;
        var descriptionScore = (1 - (double)missingDescriptionCount / totalListings) * 100;
        var locationScore = (1 - (double)missingLocationCount / totalListings) * 100;

        var weightedScore = priceScore * priceWeight +
                           imagesScore * imagesWeight +
                           descriptionScore * descriptionWeight +
                           locationScore * locationWeight;

        return Math.Round(Math.Max(0, Math.Min(100, weightedScore)), 1);
    }
}
