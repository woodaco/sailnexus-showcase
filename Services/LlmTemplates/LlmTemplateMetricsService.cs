using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.LlmTemplates;

namespace SailNexus.Services.LlmTemplates;

public class LlmTemplateMetricsService : ILlmTemplateMetricsService
{
    private const int DefaultStatsLookbackDays = 30;
    private const int WeekLookbackDays = 7;
    private const int MonthLookbackDays = 30;
    private const int RealTimeRecentValidationHours = 24;
    private const int MinValidationAttemptsForTopList = 5;
    private const int MinValidationAttemptsForAlerts = 10;
    private const int MinValidationAttemptsForUnderperforming = 5;
    private const int SufficientDataPointThreshold = 7;
    private const int TopErrorPatternLimit = 10;
    private const decimal TrendChangeThreshold = 0.05m;
    private const decimal CriticalSuccessRateThreshold = 0.3m;
    private const decimal WarningSuccessRateThreshold = 0.6m;
    private const decimal DeprecationSuccessRateThreshold = 0.3m;
    private const decimal MajorRefinementSuccessRateThreshold = 0.5m;
    private const decimal CriticalDataQualityThreshold = 30m;
    private const double CriticalProcessingDurationSeconds = 30;
    private const decimal PercentageMultiplier = 100m;
    private const string DateFormat = "yyyy-MM-dd";

    private readonly SailboatNexusContext _context;
    private readonly ILogger<LlmTemplateMetricsService> _logger;

    public LlmTemplateMetricsService(SailboatNexusContext context, ILogger<LlmTemplateMetricsService> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task TrackGeneratedTemplateAsync(LlmGeneratedTemplate template)
    {
        var metric = await GetOrCreateMetricAsync(template.Domain, DateTime.UtcNow.Date);
        metric.TemplatesGenerated++;
        await _context.SaveChangesAsync();
    }

    public async Task TrackValidationResultAsync(LlmTemplateValidationResult result)
    {
        var template = await _context.LlmGeneratedTemplates.FindAsync(result.LlmTemplateId);
        if (template == null) return;

        var metric = await GetOrCreateMetricAsync(template.Domain, result.ValidatedAt.Date);
        metric.TemplatesValidated++;

        if (result.WasSuccessful)
        {
            metric.SuccessfulExtractions++;
        }
        else
        {
            metric.FailedExtractions++;
        }

        metric.TotalListingsExtracted += result.ExtractedListingCount;
        metric.AverageDataQuality = await CalculateAverageDataQualityAsync(template.Domain, result.ValidatedAt.Date);

        await _context.SaveChangesAsync();
    }

    public async Task TrackRefinementAsync(LlmTemplateRefinement refinement)
    {
        var template = await _context.LlmGeneratedTemplates.FindAsync(refinement.LlmTemplateId);
        if (template == null) return;

        var metric = await GetOrCreateMetricAsync(template.Domain, refinement.RefinedAt.Date);
        metric.TemplatesRefined++;
        await _context.SaveChangesAsync();
    }

    private async Task<LlmTemplateMetrics> GetOrCreateMetricAsync(string domain, DateTime date)
    {
        var metric = await _context.LlmTemplateMetrics
            .FirstOrDefaultAsync(m => m.Domain == domain && m.MetricDate == date);

        if (metric == null)
        {
            metric = new LlmTemplateMetrics
            {
                Domain = domain,
                MetricDate = date
            };
            _context.LlmTemplateMetrics.Add(metric);
        }

        return metric;
    }

    private async Task<decimal> CalculateAverageDataQualityAsync(string domain, DateTime date)
    {
        var results = await _context.LlmTemplateValidationResults
            .Where(r => r.LlmGeneratedTemplate.Domain == domain && r.ValidatedAt.Date == date)
            .ToListAsync();

        return results.Count > 0 ? results.Average(r => r.DataQualityScore) : 0m;
    }

    public async Task<Dictionary<string, object>> GetPerformanceStatsAsync(string domain, DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            startDate ??= DateTime.UtcNow.AddDays(-DefaultStatsLookbackDays);
            endDate ??= DateTime.UtcNow;

            var query = _context.LlmTemplateMetrics.AsQueryable();

            if (!string.IsNullOrEmpty(domain))
                query = query.Where(m => m.Domain == domain);

            query = query.Where(m => m.MetricDate >= startDate.Value.Date && m.MetricDate <= endDate.Value.Date);

            var metrics = await query.ToListAsync();
            var hasMetrics = metrics.Count > 0;

            var stats = new Dictionary<string, object>
            {
                ["Domain"] = domain ?? "All Domains",
                ["StartDate"] = startDate.Value.ToString(DateFormat),
                ["EndDate"] = endDate.Value.ToString(DateFormat),
                ["TotalTemplatesGenerated"] = metrics.Sum(m => m.TemplatesGenerated),
                ["TotalTemplatesValidated"] = metrics.Sum(m => m.TemplatesValidated),
                ["TotalTemplatesRefined"] = metrics.Sum(m => m.TemplatesRefined),
                ["TotalSuccessfulExtractions"] = metrics.Sum(m => m.SuccessfulExtractions),
                ["TotalFailedExtractions"] = metrics.Sum(m => m.FailedExtractions),
                ["TotalListingsExtracted"] = metrics.Sum(m => m.TotalListingsExtracted),
                ["OverallSuccessRate"] = CalculateSuccessRate(metrics.Sum(m => m.SuccessfulExtractions), metrics.Sum(m => m.FailedExtractions)),
                ["AverageDataQuality"] = hasMetrics ? metrics.Average(m => m.AverageDataQuality) : 0m,
                ["ActiveDays"] = metrics.Count,
                ["TemplatesPerDay"] = hasMetrics ? metrics.Average(m => m.TemplatesGenerated) : 0
            };

            _logger.LogInformation("Generated performance stats for domain {Domain} from {StartDate} to {EndDate}",
                domain ?? "All", startDate, endDate);

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating performance stats for domain {Domain}", domain);
            throw;
        }
    }

    public async Task<Dictionary<string, decimal>> GetSuccessRatesByDomainAsync(DateTime? startDate = null, DateTime? endDate = null)
    {
        try
        {
            startDate ??= DateTime.UtcNow.AddDays(-DefaultStatsLookbackDays);
            endDate ??= DateTime.UtcNow;

            var metrics = await _context.LlmTemplateMetrics
                .Where(m => m.MetricDate >= startDate.Value.Date && m.MetricDate <= endDate.Value.Date)
                .GroupBy(m => m.Domain)
                .Select(g => new
                {
                    Domain = g.Key,
                    SuccessfulExtractions = g.Sum(m => m.SuccessfulExtractions),
                    FailedExtractions = g.Sum(m => m.FailedExtractions)
                })
                .ToListAsync();

            var successRates = metrics.ToDictionary(
                m => m.Domain,
                m => CalculateSuccessRate(m.SuccessfulExtractions, m.FailedExtractions)
            );

            _logger.LogInformation("Calculated success rates for {DomainCount} domains", successRates.Count);
            return successRates;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating success rates by domain");
            throw;
        }
    }

    public async Task<List<object>> GetTopPerformingTemplatesAsync(int limit = 10)
    {
        try
        {
            var topTemplates = await _context.LlmGeneratedTemplates
                .Where(t => t.ValidationAttempts > MinValidationAttemptsForTopList && t.IsActive)
                .OrderByDescending(t => t.SuccessRate)
                .ThenByDescending(t => t.ConfidenceScore)
                .Take(limit)
                .Select(t => new
                {
                    t.Id,
                    t.Domain,
                    t.WebsiteName,
                    t.SuccessRate,
                    t.ConfidenceScore,
                    t.ValidationAttempts,
                    t.SuccessfulExtractions,
                    t.FailedExtractions,
                    t.Status,
                    t.LastSuccessfulExtractionAt,
                    t.GeneratedAt
                })
                .ToListAsync();

            _logger.LogInformation("Retrieved {Count} top performing templates", topTemplates.Count);
            return topTemplates.Cast<object>().ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving top performing templates");
            throw;
        }
    }

    public async Task<List<object>> GetUnderperformingTemplatesAsync(decimal maxSuccessRate = 0.7m, int limit = 10)
    {
        try
        {
            var underperformingTemplates = await _context.LlmGeneratedTemplates
                .Where(t => t.ValidationAttempts > MinValidationAttemptsForTopList &&
                           t.SuccessRate < maxSuccessRate &&
                           t.IsActive &&
                           t.Status != LlmTemplateStatus.Deprecated)
                .OrderBy(t => t.SuccessRate)
                .ThenByDescending(t => t.ValidationAttempts)
                .Take(limit)
                .Select(t => new
                {
                    t.Id,
                    t.Domain,
                    t.WebsiteName,
                    t.SuccessRate,
                    t.ConfidenceScore,
                    t.ValidationAttempts,
                    t.SuccessfulExtractions,
                    t.FailedExtractions,
                    t.LastValidationError,
                    t.Status,
                    t.LastValidatedAt,
                    RecommendedAction = t.SuccessRate < DeprecationSuccessRateThreshold ? "Deprecate" : t.SuccessRate < MajorRefinementSuccessRateThreshold ? "Major Refinement" : "Minor Refinement"
                })
                .ToListAsync();

            _logger.LogInformation("Retrieved {Count} underperforming templates with success rate < {MaxRate}%",
                underperformingTemplates.Count, maxSuccessRate * PercentageMultiplier);

            return underperformingTemplates.Cast<object>().ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving underperforming templates");
            throw;
        }
    }

    public async Task<Dictionary<string, object>> GetTrendAnalysisAsync(string domain, int daysPeriod = 30)
    {
        try
        {
            var endDate = DateTime.UtcNow.Date;
            var startDate = endDate.AddDays(-daysPeriod);

            var metrics = await _context.LlmTemplateMetrics
                .Where(m => m.Domain == domain && m.MetricDate >= startDate && m.MetricDate <= endDate)
                .OrderBy(m => m.MetricDate)
                .ToListAsync();

            if (metrics.Count == 0)
            {
                return new Dictionary<string, object>
                {
                    ["Domain"] = domain,
                    ["Period"] = $"{daysPeriod} days",
                    ["Trend"] = "No Data",
                    ["HasSufficientData"] = false
                };
            }

            var firstHalf = metrics.Take(metrics.Count / 2).ToList();
            var secondHalf = metrics.Skip(metrics.Count / 2).ToList();

            var firstHalfSuccessRate = firstHalf.Count > 0 ?
                CalculateSuccessRate(firstHalf.Sum(m => m.SuccessfulExtractions), firstHalf.Sum(m => m.FailedExtractions)) : 0m;
            var secondHalfSuccessRate = secondHalf.Count > 0 ?
                CalculateSuccessRate(secondHalf.Sum(m => m.SuccessfulExtractions), secondHalf.Sum(m => m.FailedExtractions)) : 0m;

            var trendDirection = secondHalfSuccessRate > firstHalfSuccessRate + TrendChangeThreshold ? "Improving" :
                                secondHalfSuccessRate < firstHalfSuccessRate - TrendChangeThreshold ? "Declining" : "Stable";

            var analysis = new Dictionary<string, object>
            {
                ["Domain"] = domain,
                ["Period"] = $"{daysPeriod} days",
                ["StartDate"] = startDate.ToString(DateFormat),
                ["EndDate"] = endDate.ToString(DateFormat),
                ["Trend"] = trendDirection,
                ["FirstHalfSuccessRate"] = Math.Round(firstHalfSuccessRate * PercentageMultiplier, 2),
                ["SecondHalfSuccessRate"] = Math.Round(secondHalfSuccessRate * PercentageMultiplier, 2),
                ["SuccessRateChange"] = Math.Round((secondHalfSuccessRate - firstHalfSuccessRate) * PercentageMultiplier, 2),
                ["TotalExtractions"] = metrics.Sum(m => m.SuccessfulExtractions + m.FailedExtractions),
                ["OverallSuccessRate"] = Math.Round(CalculateSuccessRate(metrics.Sum(m => m.SuccessfulExtractions), metrics.Sum(m => m.FailedExtractions)) * PercentageMultiplier, 2),
                ["HasSufficientData"] = metrics.Count >= SufficientDataPointThreshold,
                ["DataPoints"] = metrics.Count
            };

            _logger.LogInformation("Generated trend analysis for domain {Domain}: {Trend} trend over {Days} days",
                domain, trendDirection, daysPeriod);

            return analysis;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating trend analysis for domain {Domain}", domain);
            throw;
        }
    }

    public async Task<object> GetRealTimeMetricsAsync()
    {
        try
        {
            var today = DateTime.UtcNow.Date;
            var thisWeek = today.AddDays(-WeekLookbackDays);
            var thisMonth = today.AddDays(-MonthLookbackDays);

            var todayMetrics = await _context.LlmTemplateMetrics
                .Where(m => m.MetricDate == today)
                .ToListAsync();

            var weekMetrics = await _context.LlmTemplateMetrics
                .Where(m => m.MetricDate >= thisWeek)
                .ToListAsync();

            var monthMetrics = await _context.LlmTemplateMetrics
                .Where(m => m.MetricDate >= thisMonth)
                .ToListAsync();

            var activeTemplates = await _context.LlmGeneratedTemplates
                .Where(t => t.IsActive && t.Status != LlmTemplateStatus.Deprecated)
                .CountAsync();

            var recentValidations = await _context.LlmTemplateValidationResults
                .Where(v => v.ValidatedAt >= DateTime.UtcNow.AddHours(-RealTimeRecentValidationHours))
                .CountAsync();

            var realTimeMetrics = new
            {
                Timestamp = DateTime.UtcNow,
                ActiveTemplates = activeTemplates,
                RecentValidations24h = recentValidations,
                Today = new
                {
                    TemplatesGenerated = todayMetrics.Sum(m => m.TemplatesGenerated),
                    SuccessfulExtractions = todayMetrics.Sum(m => m.SuccessfulExtractions),
                    FailedExtractions = todayMetrics.Sum(m => m.FailedExtractions),
                    SuccessRate = Math.Round(CalculateSuccessRate(todayMetrics.Sum(m => m.SuccessfulExtractions), todayMetrics.Sum(m => m.FailedExtractions)) * PercentageMultiplier, 2)
                },
                ThisWeek = new
                {
                    TemplatesGenerated = weekMetrics.Sum(m => m.TemplatesGenerated),
                    SuccessfulExtractions = weekMetrics.Sum(m => m.SuccessfulExtractions),
                    FailedExtractions = weekMetrics.Sum(m => m.FailedExtractions),
                    SuccessRate = Math.Round(CalculateSuccessRate(weekMetrics.Sum(m => m.SuccessfulExtractions), weekMetrics.Sum(m => m.FailedExtractions)) * PercentageMultiplier, 2),
                    AveragePerDay = weekMetrics.Count > 0 ? Math.Round(weekMetrics.Average(m => m.SuccessfulExtractions + m.FailedExtractions), 1) : 0
                },
                ThisMonth = new
                {
                    TemplatesGenerated = monthMetrics.Sum(m => m.TemplatesGenerated),
                    SuccessfulExtractions = monthMetrics.Sum(m => m.SuccessfulExtractions),
                    FailedExtractions = monthMetrics.Sum(m => m.FailedExtractions),
                    SuccessRate = Math.Round(CalculateSuccessRate(monthMetrics.Sum(m => m.SuccessfulExtractions), monthMetrics.Sum(m => m.FailedExtractions)) * PercentageMultiplier, 2),
                    UniqueDomains = monthMetrics.Select(m => m.Domain).Distinct().Count()
                }
            };

            _logger.LogInformation("Generated real-time metrics: {ActiveTemplates} active templates, {RecentValidations} recent validations",
                activeTemplates, recentValidations);

            return realTimeMetrics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating real-time metrics");
            throw;
        }
    }

    public async Task<List<object>> GetFailureAnalysisAsync(string? domain = null, int limit = 50)
    {
        try
        {
            var baseQuery = _context.LlmTemplateValidationResults
                .Where(v => !v.WasSuccessful)
                .Include(v => v.LlmGeneratedTemplate);

            var query = !string.IsNullOrEmpty(domain)
                ? baseQuery.Where(v => v.LlmGeneratedTemplate.Domain == domain)
                : baseQuery;

            var failures = await query
                .OrderByDescending(v => v.ValidatedAt)
                .Take(limit)
                .Select(v => new
                {
                    v.Id,
                    v.LlmTemplateId,
                    Domain = v.LlmGeneratedTemplate.Domain,
                    WebsiteName = v.LlmGeneratedTemplate.WebsiteName,
                    v.ValidationError,
                    v.ValidatedAt,
                    v.DataQualityScore,
                    v.ProcessingDuration,
                    TemplateConfidence = v.LlmGeneratedTemplate.ConfidenceScore,
                    TemplateStatus = v.LlmGeneratedTemplate.Status
                })
                .ToListAsync();

            var errorPatterns = failures
                .GroupBy(f => f.ValidationError)
                .Select(g => new { ErrorType = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .Take(TopErrorPatternLimit)
                .ToList();

            var analysis = failures.Select(f => new
            {
                f.Id,
                f.LlmTemplateId,
                f.Domain,
                f.WebsiteName,
                f.ValidationError,
                f.ValidatedAt,
                f.DataQualityScore,
                ProcessingDurationMs = f.ProcessingDuration.TotalMilliseconds,
                f.TemplateConfidence,
                f.TemplateStatus,
                ErrorCategory = CategorizeError(f.ValidationError),
                IsCritical = f.DataQualityScore < CriticalDataQualityThreshold || f.ProcessingDuration.TotalSeconds > CriticalProcessingDurationSeconds
            }).ToList();

            _logger.LogInformation("Generated failure analysis: {FailureCount} failures analyzed, {ErrorPatterns} unique error patterns",
                failures.Count, errorPatterns.Count);

            return analysis.Cast<object>().ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating failure analysis for domain {Domain}", domain);
            throw;
        }
    }

    public async Task CheckPerformanceAlertsAsync()
    {
        try
        {
            var underperformingTemplates = await _context.LlmGeneratedTemplates
                .Where(t => t.IsActive &&
                           t.ValidationAttempts > MinValidationAttemptsForAlerts &&
                           t.SuccessRate < WarningSuccessRateThreshold)
                .ToListAsync();

            foreach (var template in underperformingTemplates)
            {
                var alertLevel = template.SuccessRate < CriticalSuccessRateThreshold ? "CRITICAL" : "WARNING";

                _logger.LogWarning("PERFORMANCE ALERT [{AlertLevel}]: Template {TemplateId} ({Domain}) has {SuccessRate}% success rate with {Attempts} validation attempts",
                    alertLevel, template.Id, template.Domain, Math.Round(template.SuccessRate * PercentageMultiplier, 1), template.ValidationAttempts);

                    // Here you could integrate with notification services, send emails, create tickets, etc.
            }

            _logger.LogInformation("Performance alert check completed: {UnderperformingCount} templates flagged",
                underperformingTemplates.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during performance alert check");
            throw;
        }
    }

    public async Task<bool> IsTemplateUnderperformingAsync(int templateId, decimal threshold = WarningSuccessRateThreshold)
    {
        try
        {
            var template = await _context.LlmGeneratedTemplates
                .FirstOrDefaultAsync(t => t.Id == templateId);

            if (template == null || template.ValidationAttempts < MinValidationAttemptsForUnderperforming)
                return false;

            var isUnderperforming = template.SuccessRate < threshold;

            if (isUnderperforming)
            {
                _logger.LogWarning("Template {TemplateId} is underperforming with {SuccessRate}% success rate (threshold: {Threshold}%)",
                    templateId, Math.Round(template.SuccessRate * PercentageMultiplier, 1), Math.Round(threshold * PercentageMultiplier, 1));
            }

            return isUnderperforming;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if template {TemplateId} is underperforming", templateId);
            throw;
        }
    }

    private decimal CalculateSuccessRate(int successful, int failed)
    {
        var total = successful + failed;
        return total > 0 ? (decimal)successful / total : 0m;
    }

    private string CategorizeError(string? errorMessage)
    {
        if (string.IsNullOrEmpty(errorMessage))
            return "Unknown";

        var lowerError = errorMessage.ToLowerInvariant();

        return lowerError switch
        {
            var e when e.Contains("timeout") => "Timeout",
            var e when e.Contains("selector") => "Selector Error",
            var e when e.Contains("network") => "Network Error",
            var e when e.Contains("parsing") => "Parsing Error",
            var e when e.Contains("javascript") => "JavaScript Error",
            var e when e.Contains("authentication") => "Authentication Error",
            var e when e.Contains("rate limit") => "Rate Limiting",
            _ => "Other"
        };
    }

}
