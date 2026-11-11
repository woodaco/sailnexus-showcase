using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    public Task<IEnumerable<ScheduledJob>> IdentifyResourceContentionAsync(IEnumerable<ScheduledJob> jobs)
    {
        var contentionJobs = new List<ScheduledJob>();
        var jobsList = jobs.ToList();

        // Find jobs that overlap with other jobs for the same scraper
        foreach (var job in jobsList)
        {
            var overlappingJobs = jobsList.Where(j =>
                j.Id != job.Id &&
                j.ScraperConfigurationId == job.ScraperConfigurationId &&
                j.StartTime < job.EndTime &&
                j.EndTime > job.StartTime &&
                (j.Status == JobStatus.Pending || j.Status == JobStatus.Scheduled || j.Status == JobStatus.Running));

            if (overlappingJobs.Any())
            {
                contentionJobs.Add(job);
            }
        }

        return Task.FromResult<IEnumerable<ScheduledJob>>(contentionJobs.DistinctBy(j => j.Id));
    }

    // Optimization recommendations
    public async Task<IEnumerable<string>> GenerateOptimizationSuggestionsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var suggestions = new List<string>();
        var jobsList = jobs.ToList();
        var executionsList = executions.ToList();

        if (!jobsList.Any()) return suggestions;

        // Analyze load balancing
        var loadBalancingScore = await CalculateLoadBalancingScoreAsync(jobsList);
        if (loadBalancingScore < 70)
        {
            suggestions.Add("Consider redistributing jobs across different time slots to improve load balancing");
        }

        // Analyze efficiency
        var efficiencyScore = await CalculateScheduleEfficiencyScoreAsync(jobsList);
        if (efficiencyScore < 80)
        {
            suggestions.Add("Schedule optimization could reduce conflicts and improve overall efficiency");
        }

        // Check for resource contention
        var scraperGroups = jobsList.GroupBy(j => j.ScraperConfigurationId);
        foreach (var group in scraperGroups)
        {
            var scraperJobs = group.OrderBy(j => j.ScheduledTime).ToList();
            var overlappingJobs = 0;

            for (int i = 0; i < scraperJobs.Count - 1; i++)
            {
                if (scraperJobs[i].EndTime > scraperJobs[i + 1].StartTime)
                {
                    overlappingJobs++;
                }
            }

            if (overlappingJobs > 0)
            {
                suggestions.Add($"Scraper {group.Key} has {overlappingJobs} overlapping job(s) - consider adjusting schedules");
            }
        }

        // Performance analysis
        var avgSuccessRate = jobsList.Where(j => j.TotalExecutions > 0).Average(j => j.SuccessRate);
        if (avgSuccessRate < 85)
        {
            suggestions.Add("Overall success rate is below optimal - review job configurations and retry settings");
        }

        // Execution time analysis
        if (executionsList.Any())
        {
            var completedExecutions = executionsList.Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue);
            if (completedExecutions.Any())
            {
                var avgDuration = completedExecutions.Average(e => e.DurationSeconds.GetValueOrDefault()) / 60.0; // Convert to minutes
                var estimatedDurations = jobsList.Where(j => j.EstimatedDurationMinutes.HasValue).Average(j => j.EstimatedDurationMinutes.GetValueOrDefault());

                if (Math.Abs(avgDuration - estimatedDurations) > estimatedDurations * 0.3)
                {
                    suggestions.Add("Estimated job durations differ significantly from actual execution times - consider updating estimates");
                }
            }
        }

        // Check for stale or idle resources
        var idleHours = new List<int>();
        var hourlyDistribution = await CalculateHourlyDistributionAsync(jobsList);
        var averageJobsPerHour = hourlyDistribution.Values.Average();

        foreach (var hour in hourlyDistribution.Where(kvp => kvp.Value < averageJobsPerHour * 0.5))
        {
            idleHours.Add(hour.Key);
        }

        if (idleHours.Count > 6)
        {
            suggestions.Add($"Consider utilizing underused time slots: {string.Join(", ", idleHours.Take(5))}:00 hours");
        }

        return suggestions;
    }

    public async Task<IEnumerable<string>> IdentifyPerformanceBottlenecksAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var bottlenecks = new List<string>();
        var jobsList = jobs.ToList();
        var executionsList = executions.ToList();

        // Identify scrapers with high failure rates
        var scraperGroups = jobsList.GroupBy(j => j.ScraperConfigurationId);
        foreach (var group in scraperGroups)
        {
            var scraperJobs = group.ToList();
            var totalExecutions = scraperJobs.Sum(j => j.TotalExecutions);
            var totalFailures = scraperJobs.Sum(j => j.FailureCount);

            if (totalExecutions > 0)
            {
                var failureRate = (double)totalFailures / totalExecutions;
                if (failureRate > 0.2) // More than 20% failure rate
                {
                    bottlenecks.Add($"Scraper {group.Key} has high failure rate ({failureRate:P}) - investigate configuration");
                }
            }
        }

        // Identify jobs with consistently long execution times
        if (executionsList.Any())
        {
            var jobExecutionGroups = executionsList
                .Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue)
                .GroupBy(e => e.ScheduledJobId);

            foreach (var group in jobExecutionGroups)
            {
                var groupExecutions = group.ToList();
                if (groupExecutions.Count >= 3)
                {
                    var avgDuration = groupExecutions.Average(e => e.DurationSeconds.GetValueOrDefault());
                    var job = jobsList.FirstOrDefault(j => j.Id == group.Key);

                    if (job?.EstimatedDurationMinutes.HasValue == true)
                    {
                        var estimatedSeconds = job.EstimatedDurationMinutes.GetValueOrDefault() * 60;
                        if (avgDuration > estimatedSeconds * 2) // Taking twice as long as estimated
                        {
                            bottlenecks.Add($"Job {group.Key} consistently exceeds estimated duration by {(avgDuration / estimatedSeconds - 1):P}");
                        }
                    }
                }
            }
        }

        // Identify peak hour contention
        var hourlyDistribution = await CalculateHourlyDistributionAsync(jobsList);
        var maxJobsPerHour = hourlyDistribution.Values.Max();
        var averageJobsPerHour = hourlyDistribution.Values.Average();

        if (maxJobsPerHour > averageJobsPerHour * 2)
        {
            var peakHours = hourlyDistribution.Where(kvp => kvp.Value >= maxJobsPerHour * 0.8).Select(kvp => kvp.Key);
            bottlenecks.Add($"Peak hour contention detected at hours: {string.Join(", ", peakHours)}");
        }

        // Identify resource overutilization
        foreach (var group in scraperGroups)
        {
            var scraperJobs = group.OrderBy(j => j.ScheduledTime).ToList();
            var totalDuration = scraperJobs.Sum(j => j.EstimatedDurationMinutes ?? 60);
            var timeSpan = scraperJobs.Any() ?
                (scraperJobs.Max(j => j.EndTime) - scraperJobs.Min(j => j.StartTime)).TotalMinutes : 0;

            if (timeSpan > 0 && totalDuration / timeSpan > 0.8) // More than 80% utilization
            {
                bottlenecks.Add($"Scraper {group.Key} is overutilized ({totalDuration / timeSpan:P} capacity)");
            }
        }

        return bottlenecks;
    }

    public async Task<IEnumerable<string>> GenerateScheduleRecommendationsAsync(IEnumerable<ScheduledJob> jobs)
    {
        var recommendations = new List<string>();
        var jobsList = jobs.ToList();

        if (!jobsList.Any()) return recommendations;

        // Analyze current scheduling patterns
        var hourlyDistribution = await CalculateHourlyDistributionAsync(jobsList);
        var dailyDistribution = await CalculateDailyDistributionAsync(jobsList);
        var priorityDistribution = await CalculatePriorityDistributionAsync(jobsList);

        // Recommend better time distribution
        var underutilizedHours = hourlyDistribution
            .Where(kvp => kvp.Value < hourlyDistribution.Values.Average() * 0.5)
            .Select(kvp => kvp.Key)
            .ToList();

        if (underutilizedHours.Count > 4)
        {
            recommendations.Add($"Consider scheduling more jobs during underutilized hours: {string.Join(", ", underutilizedHours.Take(4))}:00");
        }

        // Recommend priority balancing
        var highPriorityJobs = priorityDistribution.GetValueOrDefault(JobPriority.High, 0) +
                              priorityDistribution.GetValueOrDefault(JobPriority.Critical, 0);
        var totalJobs = jobsList.Count;

        if (highPriorityJobs > totalJobs * 0.4)
        {
            recommendations.Add("High proportion of high-priority jobs may indicate need for priority review");
        }

        // Recommend recurring job optimization
        var recurringJobs = jobsList.Where(j => j.IsRecurring).ToList();
        if (recurringJobs.Count > totalJobs * 0.7)
        {
            recommendations.Add("Consider consolidating frequent recurring jobs to reduce scheduling overhead");
        }

        // Recommend batch processing
        var scraperGroups = jobsList.GroupBy(j => j.ScraperConfigurationId);
        foreach (var group in scraperGroups.Where(g => g.Count() > 10))
        {
            var groupJobs = group.OrderBy(j => j.ScheduledTime).ToList();
            var gaps = new List<TimeSpan>();

            for (int i = 1; i < groupJobs.Count; i++)
            {
                var gap = groupJobs[i].StartTime - groupJobs[i - 1].EndTime;
                if (gap > TimeSpan.Zero)
                    gaps.Add(gap);
            }

            if (gaps.Any() && gaps.Average(g => g.TotalMinutes) < 15)
            {
                recommendations.Add($"Scraper {group.Key} has many small gaps - consider batch processing");
            }
        }

        return recommendations;
    }

    public async Task<Dictionary<int, string>> GenerateJobSpecificRecommendationsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var recommendations = new Dictionary<int, string>();
        var jobsList = jobs.ToList();
        var executionsList = executions.ToList();

        foreach (var job in jobsList)
        {
            var jobRecommendations = new List<string>();
            var jobExecutions = executionsList.Where(e => e.ScheduledJobId == job.Id).ToList();

            // Analyze success rate
            var successRate = await CalculateJobSuccessRateAsync(job, jobExecutions);
            if (successRate < 70)
            {
                jobRecommendations.Add("Low success rate - review job configuration and error patterns");
            }

            // Analyze execution time variance
            if (jobExecutions.Count >= 3)
            {
                var completedExecutions = jobExecutions.Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue);
                if (completedExecutions.Count() >= 2)
                {
                    var durations = completedExecutions.Select(e => e.DurationSeconds.GetValueOrDefault()).ToList();
                    var avgDuration = durations.Average();
                    var variance = durations.Sum(d => Math.Pow(d - avgDuration, 2)) / durations.Count;
                    var standardDeviation = Math.Sqrt(variance);

                    if (standardDeviation > avgDuration * 0.5) // High variance
                    {
                        jobRecommendations.Add("High execution time variance - investigate performance inconsistencies");
                    }
                }
            }

            // Analyze retry patterns
            if (job.RetryCount > job.MaxRetries * 0.7)
            {
                jobRecommendations.Add("Frequently hitting retry limits - consider adjusting retry strategy");
            }

            // Analyze scheduling efficiency
            var conflicts = await DetectConflictsAsync(job, jobsList.Where(j => j.Id != job.Id));
            var conflictCount = conflicts.Count();
            if (conflictCount > 0)
            {
                jobRecommendations.Add($"Has {conflictCount} scheduling conflicts - consider rescheduling");
            }

            // Analyze resource utilization
            if (job.EstimatedDurationMinutes.HasValue && jobExecutions.Any())
            {
                var avgActualDuration = jobExecutions
                    .Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue)
                    .Average(e => e.DurationSeconds.GetValueOrDefault()) / 60.0;

                if (avgActualDuration < job.EstimatedDurationMinutes.Value * 0.5)
                {
                    jobRecommendations.Add("Actual duration much shorter than estimated - consider reducing time allocation");
                }
                else if (avgActualDuration > job.EstimatedDurationMinutes.Value * 1.5)
                {
                    jobRecommendations.Add("Frequently exceeds estimated duration - consider increasing time allocation");
                }
            }

            if (jobRecommendations.Any())
            {
                recommendations[job.Id] = string.Join("; ", jobRecommendations);
            }
        }

        return recommendations;
    }

    public async Task<IEnumerable<ScheduledJob>> SuggestJobReschedulingAsync(IEnumerable<ScheduledJob> jobs)
    {
        var suggestedJobs = new List<ScheduledJob>();
        var jobsList = jobs.ToList();

        // Find jobs that should be rescheduled
        foreach (var job in jobsList)
        {
            var shouldReschedule = false;
            var newScheduleTime = job.ScheduledTime;

            // Check for conflicts
            var conflicts = await DetectConflictsAsync(job, jobsList.Where(j => j.Id != job.Id));
            if (conflicts.Any())
            {
                shouldReschedule = true;
                newScheduleTime = await OptimizeJobSchedulingTimeAsync(job, jobsList.Where(j => j.Id != job.Id));
            }

            // Check if job is in an overloaded time slot
            var hourlyDistribution = await CalculateHourlyDistributionAsync(jobsList);
            var averageJobsPerHour = hourlyDistribution.Values.Average();
            var jobsInSameHour = hourlyDistribution.GetValueOrDefault(job.ScheduledTime.Hour, 0);

            if (jobsInSameHour > averageJobsPerHour * 1.5 && job.Priority != JobPriority.Critical)
            {
                shouldReschedule = true;
                newScheduleTime = await FindLeastLoadedHourAsync(job, jobsList);
            }

            // Check if job is scheduled during typical maintenance windows
            if (job.ScheduledTime.Hour >= 2 && job.ScheduledTime.Hour <= 4 && job.Priority != JobPriority.Critical)
            {
                shouldReschedule = true;
                // Move to business hours if not critical
                var businessHourStart = job.ScheduledTime.Date.AddHours(9);
                newScheduleTime = await OptimizeJobSchedulingTimeAsync(
                    new ScheduledJob
                    {
                        ScraperConfigurationId = job.ScraperConfigurationId,
                        ScheduledTime = businessHourStart,
                        StartTime = businessHourStart,
                        EndTime = businessHourStart.AddMinutes(job.EstimatedDurationMinutes ?? 60)
                    },
                    jobsList);
            }

            if (shouldReschedule && newScheduleTime != job.ScheduledTime)
            {
                var rescheduledJob = new ScheduledJob
                {
                    Id = job.Id,
                    ScraperConfigurationId = job.ScraperConfigurationId,
                    ScheduledTime = newScheduleTime,
                    StartTime = newScheduleTime,
                    EndTime = newScheduleTime.AddMinutes(job.EstimatedDurationMinutes ?? 60),
                    Priority = job.Priority,
                    Status = job.Status,
                    Description = job.Description + " (Rescheduled)",
                    RecurrenceType = job.RecurrenceType,
                    CronExpression = job.CronExpression
                };

                suggestedJobs.Add(rescheduledJob);
            }
        }

        return suggestedJobs;
    }

    // Data quality and validation
    public Task<bool> ValidateJobConfigurationAsync(ScheduledJob job) => Task.FromResult(!string.IsNullOrEmpty(job.JobName) && job.EndTime > job.StartTime);
    public Task<IEnumerable<string>> ValidateSchedulingConstraintsAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs) => Task.FromResult<IEnumerable<string>>(new List<string>());
    public Task<double> CalculateExpectedDataQualityScoreAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions) => Task.FromResult(85.0);
    public Task<bool> IsScheduleViableAsync(IEnumerable<ScheduledJob> jobs) => Task.FromResult(true);
    public Task<Dictionary<int, IEnumerable<string>>> ValidateBatchScheduleAsync(IEnumerable<ScheduledJob> jobs) => Task.FromResult(new Dictionary<int, IEnumerable<string>>());
}
