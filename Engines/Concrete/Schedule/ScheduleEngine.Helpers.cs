using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Helper Methods

    private DateTime MaxDateTime(DateTime date1, DateTime date2)
    {
        return date1 > date2 ? date1 : date2;
    }

    private DateTime MinDateTime(DateTime date1, DateTime date2)
    {
        return date1 < date2 ? date1 : date2;
    }

    private string GenerateConflictMessage(ScheduledJob primaryJob, ScheduledJob conflictingJob, ConflictType type)
    {
        return type switch
        {
            ConflictType.ResourceConflict => $"Resource conflict between jobs {primaryJob.Id} and {conflictingJob.Id}",
            ConflictType.TimeOverlap => $"Time overlap between jobs {primaryJob.Id} and {conflictingJob.Id}",
            ConflictType.DependencyConflict => $"Dependency conflict between jobs {primaryJob.Id} and {conflictingJob.Id}",
            _ => $"Conflict detected between jobs {primaryJob.Id} and {conflictingJob.Id}"
        };
    }

    private string GenerateConflictDescription(ScheduledJob primaryJob, ScheduledJob conflictingJob, ConflictType type)
    {
        var timeOverlap = $"Time overlap: {MaxDateTime(primaryJob.StartTime, conflictingJob.StartTime):HH:mm} - {MinDateTime(primaryJob.EndTime, conflictingJob.EndTime):HH:mm}";

        return type switch
        {
            ConflictType.ResourceConflict => $"Both jobs are scheduled to use the same scraper configuration. {timeOverlap}",
            ConflictType.TimeOverlap => $"Jobs have overlapping execution times. {timeOverlap}",
            ConflictType.DependencyConflict => $"Job {primaryJob.Id} depends on completion of job {conflictingJob.Id}",
            _ => $"Scheduling conflict detected. {timeOverlap}"
        };
    }

    private async Task<DateTime> FindLeastLoadedHourAsync(ScheduledJob job, IEnumerable<ScheduledJob> allJobs)
    {
        var hourlyLoad = await CalculateHourlyDistributionAsync(allJobs);
        var leastLoadedHour = hourlyLoad.MinBy(kvp => kvp.Value).Key;

        var targetDate = job.ScheduledTime.Date;
        return new DateTime(targetDate.Year, targetDate.Month, targetDate.Day, leastLoadedHour, 0, 0);
    }

    private double GetMedian(IEnumerable<double> values)
    {
        var sortedValues = values.OrderBy(x => x).ToList();
        if (!sortedValues.Any()) return 0;

        if (sortedValues.Count % 2 == 0)
        {
            var middle1 = sortedValues[sortedValues.Count / 2 - 1];
            var middle2 = sortedValues[sortedValues.Count / 2];
            return (middle1 + middle2) / 2;
        }
        else
        {
            return sortedValues[sortedValues.Count / 2];
        }
    }

    private async Task<DateTime> FindBestTimeSlotAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs, TimeSpan duration)
    {
        var startTime = job.ScheduledTime;
        var endTime = startTime.AddDays(2); // Look within 2 days
        var bestTime = startTime;
        var bestScore = double.MinValue;

        // Check slots every 30 minutes
        for (var checkTime = startTime; checkTime <= endTime; checkTime = checkTime.AddMinutes(30))
        {
            var tempJob = new ScheduledJob
            {
                ScraperConfigurationId = job.ScraperConfigurationId,
                StartTime = checkTime,
                EndTime = checkTime.Add(duration),
                ScheduledTime = checkTime
            };

            var conflicts = await DetectConflictsAsync(tempJob, existingJobs);
            if (!conflicts.Any())
            {
                // Calculate score based on proximity to original time and load distribution
                var timeScore = 100 - Math.Abs((checkTime - startTime).TotalHours);
                var loadScore = await CalculateLoadScoreForTimeSlotAsync(checkTime, existingJobs);
                var totalScore = timeScore + loadScore;

                if (totalScore > bestScore)
                {
                    bestScore = totalScore;
                    bestTime = checkTime;
                }
            }
        }

        return bestTime;
    }

    private Task<double> CalculateLoadScoreForTimeSlotAsync(DateTime timeSlot, IEnumerable<ScheduledJob> existingJobs)
    {
        var hour = timeSlot.Hour;
        var jobsInHour = existingJobs.Count(j => j.ScheduledTime.Hour == hour);
        var maxJobsInAnyHour = existingJobs.Any() ? existingJobs.GroupBy(j => j.ScheduledTime.Hour).Max(g => g.Count()) : 0;

        if (maxJobsInAnyHour == 0) return Task.FromResult(100.0);

        // Lower load = higher score
        return Task.FromResult(100 - ((double)jobsInHour / maxJobsInAnyHour * 100));
    }

    private async Task<DateTime> FindNextAvailableSlotAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs)
    {
        var startTime = DateTime.UtcNow.Date.AddHours(DateTime.UtcNow.Hour + 1); // Start from next hour
        var duration = TimeSpan.FromMinutes(job.EstimatedDurationMinutes ?? 60);
        var attempts = 0;
        const int maxAttempts = 168; // One week

        while (attempts < maxAttempts)
        {
            var tempJob = new ScheduledJob
            {
                ScraperConfigurationId = job.ScraperConfigurationId,
                StartTime = startTime,
                EndTime = startTime.Add(duration),
                ScheduledTime = startTime
            };

            var conflicts = await DetectConflictsAsync(tempJob, existingJobs);
            if (!conflicts.Any())
            {
                return startTime;
            }

            startTime = startTime.AddHours(1);
            attempts++;
        }

        // If no slot found, return far future
        return DateTime.UtcNow.AddDays(7);
    }

    private Task<DateTime> CalculateNextAvailableSlotForScraperAsync(int scraperId, IEnumerable<ScheduledJob> existingJobs)
    {
        var scraperJobs = existingJobs.Where(j => j.ScraperConfigurationId == scraperId).OrderBy(j => j.ScheduledTime);

        if (!scraperJobs.Any())
        {
            return Task.FromResult(DateTime.UtcNow.Date.AddHours(9)); // Start at 9 AM if no existing jobs
        }

        var lastJob = scraperJobs.MaxBy(j => j.EndTime)!;
        return Task.FromResult(lastJob.EndTime.AddMinutes(15)); // 15 minute buffer
    }

    #endregion

}
