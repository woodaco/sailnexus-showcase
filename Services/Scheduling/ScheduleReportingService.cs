using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Enums;
using SailNexus.Models.Scheduling;
using System.Text;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for schedule reporting and analytics calculations.
/// No DbContext dependencies - receives all data as parameters.
/// </summary>
public class ScheduleReportingService : IScheduleReportingService
{
    private const double PerfectSuccessRatePercent = 100.0;
    private const double TotalAvailableMemoryMB = 8192.0;
    private const double MaxPercent = 100.0;
    private const double TimeUtilizationWeightWithCpu = 0.4;
    private const double CpuUtilizationWeight = 0.3;
    private const double MemoryUtilizationWeightWithCpu = 0.2;
    private const double SuccessRateWeight = 0.1;
    private const double TimeUtilizationWeightNoCpu = 0.6;
    private const double MemoryUtilizationWeightNoCpu = 0.3;
    private const double GrowthFactor = 1.1;
    private const decimal DefaultPredictedSuccessRate = 95m;
    private const double DefaultExecutionMinutes = 30.0;
    private const decimal SuccessRateWarningThreshold = 80m;
    private const decimal HighUtilizationThreshold = 80m;
    private const decimal CriticalUtilizationThreshold = 90m;
    private const int RecommendedCapacityIncreasePercent = 25;
    private const int PredictedDemandIncreasePercent = 20;
    private const int DefaultMaxAlerts = 50;
    private const int AlertSplitDivisor = 2;

    private const string CsvFormat = "csv";
    private const string JobFailureAlertType = "JobFailure";
    private const string JobOverdueAlertType = "JobOverdue";
    private const string HighSeverity = "High";
    private const string MediumSeverity = "Medium";

    private readonly ILogger<ScheduleReportingService> _logger;

    public ScheduleReportingService(ILogger<ScheduleReportingService> logger)
    {
        _logger = logger;
    }

    public ScheduleAnalyticsDto GenerateScheduleAnalytics(
        IEnumerable<ScheduledJobExecution> executions,
        int conflictCount,
        int resolvedConflictCount,
        DateTime startDate,
        DateTime endDate)
    {
        var executionList = executions.ToList();

        var resourceUtilization = CalculateResourceUtilization(executionList, startDate, endDate);

        var analytics = new ScheduleAnalyticsDto
        {
            ReportDate = DateTime.UtcNow,
            PeriodStart = startDate,
            PeriodEnd = endDate,
            TotalJobs = executionList.Count,
            CompletedJobs = executionList.Count(e => e.Status == JobStatus.Completed),
            FailedJobs = executionList.Count(e => e.Status == JobStatus.Failed),
            PendingJobs = executionList.Count(e => e.Status == JobStatus.Pending),
            SuccessRate = executionList.Count > 0
                ? (double)executionList.Count(e => e.Status == JobStatus.Completed) / executionList.Count * MaxPercent
                : PerfectSuccessRatePercent,
            AverageExecutionTime = TimeSpan.FromSeconds(
                executionList.Where(e => e.DurationSeconds.HasValue).DefaultIfEmpty().Average(e => e?.DurationSeconds ?? 0)),
            TotalExecutionTime = TimeSpan.FromSeconds(
                executionList.Where(e => e.DurationSeconds.HasValue).Sum(e => e.DurationSeconds!.Value)),
            ConflictCount = conflictCount,
            ResolvedConflictCount = resolvedConflictCount,
            ResourceUtilization = resourceUtilization
        };

        return analytics;
    }

    public IEnumerable<ScraperResourceUtilizationDto> GenerateResourceUtilizationReport(
        IEnumerable<ScheduledJobExecution> executions,
        DateTime startDate,
        DateTime endDate)
    {
        var executionList = executions.ToList();
        var totalPeriodSeconds = (endDate - startDate).TotalSeconds;

        var utilizationByResource = executionList
            .Where(e => e.ScheduledJob?.ScraperConfiguration != null && e.ScheduledJob.ScraperConfigurationId.HasValue)
            .GroupBy(e => e.ScheduledJob!.ScraperConfigurationId!.Value)
            .Select(g => new ScraperResourceUtilizationDto
            {
                AnalysisDate = DateTime.UtcNow,
                PeriodStartDate = startDate,
                PeriodEndDate = endDate,
                ScraperUtilization = new Dictionary<int, double>
                {
                    { g.Key, totalPeriodSeconds > 0
                        ? g.Where(e => e.DurationSeconds.HasValue).Sum(e => e.DurationSeconds!.Value) / totalPeriodSeconds * MaxPercent
                        : 0 }
                }
            });

        return utilizationByResource;
    }

    public IEnumerable<JobAlertDto> GetScheduleAlerts(
        IEnumerable<ScheduledJob> failedJobs,
        IEnumerable<ScheduledJob> overdueJobs,
        int maxAlerts = DefaultMaxAlerts)
    {
        var alerts = new List<JobAlertDto>();
        var perCategoryLimit = maxAlerts / AlertSplitDivisor;

        // Failed jobs alerts
        alerts.AddRange(failedJobs.Take(perCategoryLimit).Select(j => new JobAlertDto
        {
            JobId = j.Id,
            AlertType = JobFailureAlertType,
            Severity = HighSeverity,
            Message = $"Job failed: {j.LastErrorMessage ?? "Unknown error"}",
            CreatedAt = j.LastErrorTime ?? DateTime.UtcNow,
            IsResolved = false
        }));

        // Overdue jobs alerts
        alerts.AddRange(overdueJobs.Take(perCategoryLimit).Select(j => new JobAlertDto
        {
            JobId = j.Id,
            AlertType = JobOverdueAlertType,
            Severity = MediumSeverity,
            Message = $"Job is overdue by {DateTime.UtcNow - j.ScheduledTime:hh\\:mm}",
            CreatedAt = j.ScheduledTime,
            IsResolved = false
        }));

        return alerts.Take(maxAlerts);
    }

    public SchedulingSystemPerformanceDto GenerateSystemPerformanceSnapshot(
        int runningJobCount,
        int queuedJobCount,
        IEnumerable<ScheduledJobExecution> recentExecutions)
    {
        var executionList = recentExecutions.ToList();
        var cpuSamples = executionList.Where(e => e.CpuUsagePercent.HasValue).ToList();
        var memorySamples = executionList.Where(e => e.MemoryUsageMB.HasValue).ToList();

        return new SchedulingSystemPerformanceDto
        {
            Timestamp = DateTime.UtcNow,
            ActiveJobCount = runningJobCount,
            QueueDepth = queuedJobCount,
            ThroughputJobsPerHour = executionList.Count,
            CpuUtilization = cpuSamples.Count > 0
                ? cpuSamples.Average(e => e.CpuUsagePercent!.Value)
                : 0,
            MemoryUtilizationMB = memorySamples.Count > 0
                ? memorySamples.Sum(e => e.MemoryUsageMB!.Value)
                : 0
        };
    }

    public ScheduleForecastDto GenerateScheduleForecast(
        IEnumerable<ScheduledJob> historicalJobs,
        TimeSpan forecastPeriod)
    {
        var jobList = historicalJobs.ToList();

        var forecast = new ScheduleForecastDto
        {
            ForecastDate = DateTime.UtcNow,
            ForecastPeriod = forecastPeriod,
            PredictedJobCount = (int)(jobList.Count * GrowthFactor),
            PredictedSuccessRate = jobList.Count > 0
                ? (decimal)(jobList.Count(j => j.Status == JobStatus.Completed) * MaxPercent / jobList.Count)
                : DefaultPredictedSuccessRate,
            PredictedAverageExecutionTime = (decimal)(jobList
                .Where(j => j.ActualDurationMinutes.HasValue)
                .Select(j => (double)j.ActualDurationMinutes!.Value)
                .DefaultIfEmpty(DefaultExecutionMinutes)
                .Average())
        };

        if (forecast.PredictedSuccessRate < SuccessRateWarningThreshold)
        {
            forecast.CapacityWarnings = new[] { "Success rate trending downward" };
            forecast.Recommendations = new[] { "Review failed job patterns", "Consider increasing retry limits" };
        }

        return forecast;
    }

    public byte[] ExportScheduleData(IEnumerable<ScheduledJob> jobs, string format = CsvFormat)
    {
        var jobList = jobs.ToList();

        if (Infrastructure.EnumExtensions.TryParseInsensitive<ExportFormat>(format, out var parsedFormat) && parsedFormat == ExportFormat.Csv
            || format.Equals(CsvFormat, StringComparison.OrdinalIgnoreCase))
        {
            var csv = new StringBuilder();
            csv.AppendLine("JobId,JobName,Status,CreatedAt,LastRunTime,SuccessCount,FailureCount");

            foreach (var job in jobList)
            {
                csv.AppendLine($"{job.Id},{job.Description ?? "N/A"},{job.Status},{job.CreatedAt:yyyy-MM-dd HH:mm:ss},{job.LastRunTime:yyyy-MM-dd HH:mm:ss},{job.SuccessCount},{job.FailureCount}");
            }

            return Encoding.UTF8.GetBytes(csv.ToString());
        }

        throw new NotSupportedException($"Export format '{format}' is not supported");
    }

    public double CalculateResourceUtilization(
        IEnumerable<ScheduledJobExecution> executions,
        DateTime startDate,
        DateTime endDate)
    {
        var executionList = executions.ToList();

        try
        {
            if (executionList.Count == 0)
                return 0.0;

            // Total time period in seconds
            var totalPeriodSeconds = (endDate - startDate).TotalSeconds;
            if (totalPeriodSeconds <= 0)
                return 0.0;

            var totalExecutionSeconds = executionList
                .Where(e => e.DurationSeconds.HasValue)
                .Sum(e => e.DurationSeconds!.Value);

            // Calculate CPU utilization if available
            var cpuUtilization = executionList
                .Where(e => e.CpuUsagePercent.HasValue && e.DurationSeconds.HasValue)
                .Select(e => e.CpuUsagePercent!.Value * (e.DurationSeconds!.Value / totalPeriodSeconds))
                .Sum();

            // Calculate memory pressure (normalized to 0-100 scale)
            var avgMemoryUsageMB = executionList
                .Where(e => e.MemoryUsageMB.HasValue)
                .DefaultIfEmpty()
                .Average(e => e?.MemoryUsageMB ?? 0);

            var memoryUtilization = Math.Min(MaxPercent, (avgMemoryUsageMB / TotalAvailableMemoryMB) * MaxPercent);

            // Time utilization (what percentage of time was spent executing)
            var timeUtilization = Math.Min(MaxPercent, (totalExecutionSeconds / totalPeriodSeconds) * MaxPercent);

            var successRate = executionList.Count(e => e.Status == JobStatus.Completed) / (double)executionList.Count;

            // Composite resource utilization score
            // Weighted average: 40% time, 30% CPU, 20% memory, 10% success rate (or 60/30/10 without CPU data)
            double utilization;
            if (cpuUtilization > 0)
            {
                utilization = (timeUtilization * TimeUtilizationWeightWithCpu) +
                             (cpuUtilization * CpuUtilizationWeight) +
                             (memoryUtilization * MemoryUtilizationWeightWithCpu) +
                             (successRate * MaxPercent * SuccessRateWeight);
            }
            else
            {
                utilization = (timeUtilization * TimeUtilizationWeightNoCpu) +
                             (memoryUtilization * MemoryUtilizationWeightNoCpu) +
                             (successRate * MaxPercent * SuccessRateWeight);
            }

            return Math.Min(MaxPercent, Math.Max(0, utilization));
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error calculating resource utilization, returning default value");
            return 0.0;
        }
    }

    public CapacityPlanningDto GenerateCapacityPlanningReport(
        int currentJobCount,
        int totalJobCount,
        DateTime planningHorizon)
    {
        var utilizationRate = totalJobCount > 0 ? (decimal)currentJobCount / totalJobCount * (decimal)MaxPercent : 0;

        return new CapacityPlanningDto
        {
            PlanningHorizon = planningHorizon,
            CurrentCapacityUtilization = utilizationRate,
            PredictedDemandIncrease = PredictedDemandIncreasePercent,
            RecommendedCapacityIncrease = utilizationRate > HighUtilizationThreshold ? RecommendedCapacityIncreasePercent : 0,
            BottleneckPredictions = utilizationRate > CriticalUtilizationThreshold
                ? new[] { "High system utilization detected" }
                : Array.Empty<string>(),
            InvestmentRecommendations = utilizationRate > HighUtilizationThreshold
                ? new[] { "Consider adding more worker processes", "Optimize job scheduling" }
                : Array.Empty<string>()
        };
    }
}
