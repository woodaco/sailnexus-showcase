using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Concrete;

public class SchedulingManager : ISchedulingManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SchedulingManager> _logger;
    private readonly IRecurringJobManager _recurringJobManager;

    // Peak hours definition (can be configured)
    private readonly HashSet<int> _peakHours = new() { 8, 9, 10, 11, 14, 15, 16, 17 };
    private readonly int _maxConcurrentScrapers = 5; // Can be made configurable

    public SchedulingManager(
        SailboatNexusContext context,
        ILogger<SchedulingManager> logger,
        IRecurringJobManager recurringJobManager)
    {
        _context = context;
        _logger = logger;
        _recurringJobManager = recurringJobManager;
    }

    public async Task<ScheduleValidationResultDto> ValidateScheduleAsync(int scraperId, string cronExpression, string? timeZone = null)
    {
        var result = new ScheduleValidationResultDto();

        try
        {
            // Validate cron expression format
            if (!IsValidCronExpression(cronExpression))
            {
                result.Errors.Add(new ScheduleValidationError
                {
                    Code = "INVALID_CRON",
                    Message = "Invalid cron expression format",
                    Field = "cronExpression"
                });
            }

            // Validate timezone
            if (!string.IsNullOrEmpty(timeZone) && !IsValidTimeZone(timeZone))
            {
                result.Errors.Add(new ScheduleValidationError
                {
                    Code = "INVALID_TIMEZONE",
                    Message = "Invalid timezone identifier",
                    Field = "timeZone"
                });
            }

            if (result.Errors.Any())
            {
                result.IsValid = false;
                result.Message = "Schedule validation failed";
                return result;
            }

            // Generate analysis
            result.Analysis = await GenerateScheduleAnalysisAsync(cronExpression, timeZone);

            // Check for potential issues
            await CheckScheduleWarningsAsync(scraperId, cronExpression, timeZone, result);

            result.IsValid = true;
            result.Message = "Schedule is valid";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating schedule for scraper {ScraperConfigurationId}", scraperId);
            result.IsValid = false;
            result.Message = "Validation error occurred";
            result.Errors.Add(new ScheduleValidationError
            {
                Code = "VALIDATION_ERROR",
                Message = ex.Message
            });
        }

        return result;
    }

    public async Task<List<ScheduleConflictDto>> DetectConflictsAsync(int scraperId, string cronExpression, string? timeZone = null, CancellationToken cancellationToken = default)
    {
        var conflicts = new List<ScheduleConflictDto>();

        try
        {
            var nextExecutions = await GetNextExecutionTimesAsync(cronExpression, timeZone, 20);
            var existingScrapers = await _context.ScraperConfigurations
                .Where(s => s.Id != scraperId && s.IsActive && !string.IsNullOrEmpty(s.ScheduleCron))
                .ToListAsync(cancellationToken);

            foreach (var execution in nextExecutions)
            {
                var conflictingScrapers = new List<ConflictingScraperDto>();

                foreach (var existingScraper in existingScrapers)
                {
                    var existingExecutions = await GetNextExecutionTimesAsync(
                        existingScraper.ScheduleCron!,
                        null, // Use server timezone for existing schedules
                        20);

                    // Check for time conflicts (within 15 minutes)
                    var timeConflicts = existingExecutions.Where(e =>
                        Math.Abs((e - execution).TotalMinutes) <= 15).ToList();

                    if (timeConflicts.Any())
                    {
                        conflictingScrapers.Add(new ConflictingScraperDto
                        {
                            ScraperConfigurationId = existingScraper.Id,
                            ScraperName = existingScraper.Name,
                            CronExpression = existingScraper.ScheduleCron!,
                            PriorityLevel = 5, // Default priority
                            EstimatedRunTime = timeConflicts.First(),
                            EstimatedDurationMinutes = 30 // Default estimate
                        });
                    }
                }

                if (conflictingScrapers.Any())
                {
                    var conflict = new ScheduleConflictDto
                    {
                        Type = ConflictType.ResourceOverlap,
                        Message = $"Potential resource conflict at {execution:yyyy-MM-dd HH:mm}",
                        ConflictTime = execution,
                        ConflictingScrapers = conflictingScrapers,
                        Severity = conflictingScrapers.Count > 2 ? ConflictSeverity.Major : ConflictSeverity.Medium
                    };

                    conflict.Suggestions.Add("Consider adjusting schedule to avoid overlap");
                    conflict.Suggestions.Add("Reduce scraper concurrency");
                    if (_peakHours.Contains(execution.Hour))
                    {
                        conflict.Suggestions.Add("Schedule during off-peak hours for better performance");
                    }

                    conflicts.Add(conflict);
                }
            }

            // Check for same target site conflicts
            await DetectSameTargetConflictsAsync(scraperId, cronExpression, timeZone, conflicts);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error detecting conflicts for scraper {ScraperConfigurationId}", scraperId);
        }

        return conflicts.Take(10).ToList(); // Limit to most critical conflicts
    }

    public Task<List<DateTime>> GetNextExecutionTimesAsync(string cronExpression, string? timeZone = null, int count = 10)
    {
        var executions = new List<DateTime>();

        try
        {
            var timezone = !string.IsNullOrEmpty(timeZone) ?
                TimeZoneInfo.FindSystemTimeZoneById(timeZone) :
                TimeZoneInfo.Local;

            var now = TimeZoneInfo.ConvertTime(DateTime.UtcNow, timezone);

            // Simple cron parsing for common patterns
            var nextExecution = now.Date.AddDays(1).AddHours(9); // Default fallback

            // Parse common cron patterns
            if (TryParseCronExpression(cronExpression, out var cronParts))
            {
                var minute = cronParts.Minute;
                var hour = cronParts.Hour;
                var dayOfMonth = cronParts.DayOfMonth;
                var month = cronParts.Month;
                var dayOfWeek = cronParts.DayOfWeek;

                for (int i = 0; i < count * 7 && executions.Count < count; i++)
                {
                    var candidate = now.AddDays(i);

                    if (IsExecutionDay(candidate, dayOfMonth, dayOfWeek))
                    {
                        var execution = new DateTime(candidate.Year, candidate.Month, candidate.Day, hour, minute, 0);
                        if (execution > now)
                        {
                            executions.Add(execution);
                        }
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating next execution times for cron: {CronExpression}", cronExpression);
        }

        return Task.FromResult(executions.Take(count).ToList());
    }

    public async Task<List<ScheduledExecutionDto>> GetScheduledExecutionsAsync(DateTime startDate, DateTime endDate, string? timeZone = null, CancellationToken cancellationToken = default)
    {
        var executions = new List<ScheduledExecutionDto>();

        try
        {
            var activeScrapers = await _context.ScraperConfigurations
                .Where(s => s.IsActive && !string.IsNullOrEmpty(s.ScheduleCron))
                .ToListAsync(cancellationToken);

            foreach (var scraper in activeScrapers)
            {
                var nextExecutions = await GetNextExecutionTimesAsync(scraper.ScheduleCron!, timeZone, 50);
                var filteredExecutions = nextExecutions.Where(e => e >= startDate && e <= endDate);

                foreach (var execution in filteredExecutions)
                {
                    executions.Add(new ScheduledExecutionDto
                    {
                        ScraperConfigurationId = scraper.Id,
                        ScraperName = scraper.Name,
                        ScheduledTime = execution,
                        LocalTime = string.IsNullOrEmpty(timeZone) ? execution :
                            TimeZoneInfo.ConvertTime(execution, TimeZoneInfo.FindSystemTimeZoneById(timeZone)),
                        TimeZone = timeZone ?? TimeZoneInfo.Local.Id,
                        EstimatedDurationMinutes = 30, // Default estimate
                        PriorityLevel = 5, // Default priority
                        Status = ExecutionStatus.Scheduled,
                        Tags = new List<string> { "scraper" }
                    });
                }
            }

            executions = executions.OrderBy(e => e.ScheduledTime).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduled executions");
        }

        return executions;
    }

    public async Task<bool> UpdateScheduleAsync(int scraperId, ScheduleRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var scraper = await _context.ScraperConfigurations.FindAsync(scraperId, cancellationToken);
            if (scraper == null) return false;

            // Validate the schedule first
            var validation = await ValidateScheduleAsync(scraperId, request.CronExpression, request.TimeZone);
            if (!validation.IsValid) return false;

            // Update scraper configuration
            scraper.ScheduleCron = request.CronExpression;
            scraper.UpdatedAt = DateTime.UtcNow;

            // Update Hangfire job
            var jobId = $"scraper-{scraper.Id}";
            if (scraper.IsActive)
            {
                _recurringJobManager.AddOrUpdate<IScraperLifecycleManager>(
                    jobId,
                    service => service.ExecuteScrapingRunAsync(scraper.Id, null, default),
                    request.CronExpression);
            }

            await _context.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating schedule for scraper {ScraperConfigurationId}", scraperId);
            return false;
        }
    }

    public async Task<ScheduleOptimizationSuggestionDto> GetOptimizationSuggestionsAsync(List<int> scraperIds, CancellationToken cancellationToken = default)
    {
        var suggestions = new ScheduleOptimizationSuggestionDto
        {
            Title = "Schedule Optimization Recommendations",
            Description = "Suggestions to improve scraper schedule distribution and performance"
        };

        try
        {
            var scrapers = await _context.ScraperConfigurations
                .Where(s => scraperIds.Contains(s.Id) && s.IsActive && !string.IsNullOrEmpty(s.ScheduleCron))
                .ToListAsync(cancellationToken);

            // Analyze current load distribution
            suggestions.LoadAnalysis = await AnalyzeLoadDistributionAsync(scrapers);

            // Generate optimization suggestions
            suggestions.Suggestions = await GenerateOptimizationSuggestionsAsync(scrapers, suggestions.LoadAnalysis);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating optimization suggestions");
            suggestions.Description = "Error occurred while analyzing schedules";
        }

        return suggestions;
    }

    private bool IsValidCronExpression(string cronExpression)
    {
        if (string.IsNullOrWhiteSpace(cronExpression)) return false;

        var parts = cronExpression.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length == 5; // Standard cron format: minute hour day month dayofweek
    }

    private bool IsValidTimeZone(string timeZone)
    {
        try
        {
            TimeZoneInfo.FindSystemTimeZoneById(timeZone);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task<ScheduleAnalysisDto> GenerateScheduleAnalysisAsync(string cronExpression, string? timeZone)
    {
        var analysis = new ScheduleAnalysisDto
        {
            CronExpression = cronExpression,
            TimeZone = timeZone ?? TimeZoneInfo.Local.Id
        };

        try
        {
            analysis.NextExecutions = await GetNextExecutionTimesAsync(cronExpression, timeZone, 10);

            if (analysis.NextExecutions.Count > 1)
            {
                var intervals = analysis.NextExecutions.Zip(analysis.NextExecutions.Skip(1),
                    (first, second) => (second - first).TotalHours).ToList();

                analysis.AverageIntervalHours = intervals.Any() ? intervals.Average() : 0;
                analysis.ExecutionsPerDay = (int)(24 / Math.Max(analysis.AverageIntervalHours, 0.1));
                analysis.ExecutionsPerWeek = analysis.ExecutionsPerDay * 7;
            }

            analysis.PeakHours = analysis.NextExecutions
                .Where(e => _peakHours.Contains(e.Hour))
                .Select(e => e.Hour.ToString("00") + ":00")
                .Distinct()
                .ToList();

            analysis.HasWeekendExecutions = analysis.NextExecutions
                .Any(e => e.DayOfWeek == DayOfWeek.Saturday || e.DayOfWeek == DayOfWeek.Sunday);

            analysis.HasNightTimeExecutions = analysis.NextExecutions
                .Any(e => e.Hour >= 22 || e.Hour <= 6);

            analysis.Description = GenerateScheduleDescription(cronExpression);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating schedule analysis");
            analysis.Description = "Unable to analyze schedule";
        }

        return analysis;
    }

    private async Task CheckScheduleWarningsAsync(int scraperId, string cronExpression, string? timeZone, ScheduleValidationResultDto result)
    {
        var nextExecutions = await GetNextExecutionTimesAsync(cronExpression, timeZone, 5);

        // Check for peak hour executions
        var peakExecutions = nextExecutions.Where(e => _peakHours.Contains(e.Hour)).ToList();
        if (peakExecutions.Any())
        {
            result.Warnings.Add(new ScheduleValidationWarning
            {
                Code = "PEAK_HOURS",
                Message = "Schedule includes peak hours which may impact performance",
                Suggestion = "Consider scheduling during off-peak hours (19:00-07:00)"
            });
        }

        // Check for very frequent executions
        if (result.Analysis.AverageIntervalHours < 1)
        {
            result.Warnings.Add(new ScheduleValidationWarning
            {
                Code = "HIGH_FREQUENCY",
                Message = "Very frequent executions may overload the target site",
                Suggestion = "Consider increasing interval to at least 1 hour"
            });
        }

        // Check for weekend executions
        if (result.Analysis.HasWeekendExecutions)
        {
            result.Warnings.Add(new ScheduleValidationWarning
            {
                Code = "WEEKEND_EXECUTION",
                Message = "Weekend executions detected",
                Suggestion = "Verify if weekend scraping is necessary for this data source"
            });
        }
    }

    private async Task DetectSameTargetConflictsAsync(int scraperId, string cronExpression, string? timeZone, List<ScheduleConflictDto> conflicts, CancellationToken cancellationToken = default)
    {
        var scraper = await _context.ScraperConfigurations.FindAsync(scraperId, cancellationToken);
        if (scraper == null) return;

        var sameTypeScrapers = await _context.ScraperConfigurations
            .Where(s => s.Id != scraperId && s.IsActive)
            .ToListAsync(cancellationToken);

        if (sameTypeScrapers.Any())
        {
            var nextExecutions = await GetNextExecutionTimesAsync(cronExpression, timeZone, 5);

            foreach (var execution in nextExecutions)
            {
                var conflictingScrapers = new List<ConflictingScraperDto>();

                foreach (var sameScraper in sameTypeScrapers)
                {
                    if (!string.IsNullOrEmpty(sameScraper.ScheduleCron))
                    {
                        var sameExecutions = await GetNextExecutionTimesAsync(sameScraper.ScheduleCron, null, 5);
                        var closeExecutions = sameExecutions.Where(e => Math.Abs((e - execution).TotalMinutes) <= 30);

                        if (closeExecutions.Any())
                        {
                            conflictingScrapers.Add(new ConflictingScraperDto
                            {
                                ScraperConfigurationId = sameScraper.Id,
                                ScraperName = sameScraper.Name,
                                CronExpression = sameScraper.ScheduleCron,
                                EstimatedRunTime = closeExecutions.Min()
                            });
                        }
                    }
                }

                if (conflictingScrapers.Any())
                {
                    conflicts.Add(new ScheduleConflictDto
                    {
                        Type = ConflictType.SameTargetSite,
                        Message = $"Multiple scrapers scheduled near {execution:HH:mm}",
                        ConflictTime = execution,
                        ConflictingScrapers = conflictingScrapers,
                        Severity = ConflictSeverity.Major,
                        Suggestions = new List<string>
                        {
                            "Stagger execution times by at least 30 minutes",
                            "Consider consolidating into a single scraper run",
                            "Add random delay to avoid simultaneous requests"
                        }
                    });
                }
            }
        }
    }

    private bool TryParseCronExpression(string cronExpression, out CronParts cronParts)
    {
        cronParts = new CronParts();

        try
        {
            var parts = cronExpression.Split(' ');
            if (parts.Length != 5) return false;

            cronParts.Minute = ParseCronField(parts[0], 0, 59);
            cronParts.Hour = ParseCronField(parts[1], 0, 23);
            cronParts.DayOfMonth = ParseCronField(parts[2], 1, 31);
            cronParts.Month = ParseCronField(parts[3], 1, 12);
            cronParts.DayOfWeek = ParseCronField(parts[4], 0, 6);

            return true;
        }
        catch
        {
            return false;
        }
    }

    private int ParseCronField(string field, int min, int max)
    {
        if (field == "*") return min;
        if (int.TryParse(field, out var value) && value >= min && value <= max)
            return value;
        return min;
    }

    private bool IsExecutionDay(DateTime date, int dayOfMonth, int dayOfWeek)
    {
        // Simplified day matching - would need more complex logic for full cron support
        return dayOfMonth == -1 || date.Day == dayOfMonth ||
               dayOfWeek == -1 || (int)date.DayOfWeek == dayOfWeek;
    }

    private string GenerateScheduleDescription(string cronExpression)
    {
        // Simple description generator - would need more sophisticated parsing for full descriptions
        var parts = cronExpression.Split(' ');
        if (parts.Length != 5) return "Custom schedule";

        var minute = parts[0];
        var hour = parts[1];
        var day = parts[2];
        var month = parts[3];
        var dayOfWeek = parts[4];

        if (minute == "0" && hour != "*" && day == "*" && month == "*" && dayOfWeek == "*")
            return $"Daily at {hour}:00";

        if (minute != "*" && hour != "*" && day == "*" && month == "*" && dayOfWeek == "*")
            return $"Daily at {hour}:{minute.PadLeft(2, '0')}";

        return "Custom schedule";
    }

    private async Task<LoadDistributionAnalysisDto> AnalyzeLoadDistributionAsync(List<ScraperConfiguration> scrapers)
    {
        var analysis = new LoadDistributionAnalysisDto();
        var hourlyLoad = new Dictionary<int, int>();

        // Initialize hourly load
        for (int i = 0; i < 24; i++) hourlyLoad[i] = 0;

        foreach (var scraper in scrapers)
        {
            if (string.IsNullOrEmpty(scraper.ScheduleCron)) continue;

            var executions = await GetNextExecutionTimesAsync(scraper.ScheduleCron, null, 10);
            foreach (var execution in executions)
            {
                hourlyLoad[execution.Hour]++;
            }
        }

        analysis.HourlyLoad = hourlyLoad;
        analysis.TotalConcurrentScrapers = hourlyLoad.Values.Max();
        analysis.MaxRecommendedConcurrent = _maxConcurrentScrapers;

        var avgLoad = hourlyLoad.Values.Average();
        var maxLoad = hourlyLoad.Values.Max();
        analysis.LoadBalance = maxLoad > 0 ? (1 - (maxLoad - avgLoad) / maxLoad) * 100 : 100;

        analysis.PeakHours = hourlyLoad
            .Where(kvp => kvp.Value > avgLoad * 1.5)
            .Select(kvp => $"{kvp.Key:00}:00")
            .ToList();

        analysis.OffPeakHours = hourlyLoad
            .Where(kvp => kvp.Value < avgLoad * 0.5)
            .Select(kvp => $"{kvp.Key:00}:00")
            .ToList();

        return analysis;
    }

    private Task<List<OptimizationSuggestion>> GenerateOptimizationSuggestionsAsync(
        List<ScraperConfiguration> scrapers,
        LoadDistributionAnalysisDto loadAnalysis)
    {
        var suggestions = new List<OptimizationSuggestion>();

        // Check for overloaded hours
        foreach (var hourLoad in loadAnalysis.HourlyLoad.Where(kvp => kvp.Value > _maxConcurrentScrapers))
        {
            var overloadedScrapers = scrapers.Where(s => !string.IsNullOrEmpty(s.ScheduleCron)).ToList();

            foreach (var scraper in overloadedScrapers.Take(hourLoad.Value - _maxConcurrentScrapers))
            {
                var offPeakHour = loadAnalysis.OffPeakHours.FirstOrDefault();
                if (offPeakHour != null)
                {
                    suggestions.Add(new OptimizationSuggestion
                    {
                        ScraperConfigurationId = scraper.Id,
                        ScraperName = scraper.Name,
                        Type = SuggestionType.SpreadLoad,
                        CurrentSchedule = scraper.ScheduleCron!,
                        SuggestedSchedule = $"0 {offPeakHour.Split(':')[0]} * * *",
                        Reason = $"Reduce load during peak hour {hourLoad.Key:00}:00",
                        ImpactScore = 8
                    });
                }
            }
        }

        return Task.FromResult(suggestions);
    }

    private class CronParts
    {
        public int Minute { get; set; } = -1;
        public int Hour { get; set; } = -1;
        public int DayOfMonth { get; set; } = -1;
        public int Month { get; set; } = -1;
        public int DayOfWeek { get; set; } = -1;
    }
}
