using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Scheduling Intelligence and Optimization

    public async Task<DateTime> OptimizeJobSchedulingTimeAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs)
    {
        var originalTime = job.ScheduledTime;
        var jobDuration = job.EstimatedDurationMinutes ?? 60;

        // Find the earliest time slot that doesn't conflict
        var currentTime = originalTime;
        var maxAttempts = 24; // Try up to 24 hours ahead
        var attempt = 0;

        while (attempt < maxAttempts)
        {
            var tempJob = new ScheduledJob
            {
                ScraperConfigurationId = job.ScraperConfigurationId,
                StartTime = currentTime,
                EndTime = currentTime.AddMinutes(jobDuration),
                ScheduledTime = currentTime
            };

            var conflicts = await DetectConflictsAsync(tempJob, existingJobs);
            if (!conflicts.Any())
            {
                return currentTime;
            }

            // Move to next hour
            currentTime = currentTime.AddHours(1);
            attempt++;
        }

        return originalTime; // Return original if no optimal time found
    }

    public async Task<IEnumerable<ScheduledJob>> OptimizeScheduleBatchAsync(IEnumerable<ScheduledJob> jobs)
    {
        var optimizedJobs = jobs.ToList();
        var changed = true;
        var iterations = 0;
        var maxIterations = 5;

        while (changed && iterations < maxIterations)
        {
            changed = false;
            iterations++;

            for (int i = 0; i < optimizedJobs.Count; i++)
            {
                var currentJob = optimizedJobs[i];
                var otherJobs = optimizedJobs.Where((j, index) => index != i);
                var optimizedTime = await OptimizeJobSchedulingTimeAsync(currentJob, otherJobs);

                if (optimizedTime != currentJob.ScheduledTime)
                {
                    currentJob.ScheduledTime = optimizedTime;
                    currentJob.StartTime = optimizedTime;
                    currentJob.EndTime = optimizedTime.AddMinutes(currentJob.EstimatedDurationMinutes ?? 60);
                    changed = true;
                }
            }
        }

        return optimizedJobs;
    }

    public async Task<Dictionary<int, DateTime>> CalculateOptimalSchedulingTimesAsync(IEnumerable<ScheduledJob> jobs)
    {
        var result = new Dictionary<int, DateTime>();
        var jobsList = jobs.ToList();

        // Sort by priority (highest first) then by original scheduled time
        var prioritizedJobs = jobsList
            .OrderByDescending(j => j.Priority)
            .ThenBy(j => j.ScheduledTime)
            .ToList();

        var scheduledJobs = new List<ScheduledJob>();

        foreach (var job in prioritizedJobs)
        {
            var optimalTime = await OptimizeJobSchedulingTimeAsync(job, scheduledJobs);
            result[job.Id] = optimalTime;

            // Add this job to the scheduled list for future conflict detection
            scheduledJobs.Add(new ScheduledJob
            {
                Id = job.Id,
                ScraperConfigurationId = job.ScraperConfigurationId,
                ScheduledTime = optimalTime,
                StartTime = optimalTime,
                EndTime = optimalTime.AddMinutes(job.EstimatedDurationMinutes ?? 60)
            });
        }

        return result;
    }

    public async Task<double> CalculateScheduleEfficiencyScoreAsync(IEnumerable<ScheduledJob> jobs)
    {
        if (!jobs.Any()) return 100.0;

        var totalJobs = jobs.Count();
        var conflicts = new List<ScheduleConflict>();

        // Calculate total conflicts
        foreach (var job in jobs)
        {
            var jobConflicts = await DetectConflictsAsync(job, jobs.Where(j => j.Id != job.Id));
            conflicts.AddRange(jobConflicts);
        }

        var conflictCount = conflicts.Count / 2; // Divide by 2 as each conflict is counted twice
        var efficiencyScore = Math.Max(0, 100.0 - ((double)conflictCount / totalJobs * 100));

        return Math.Min(100.0, efficiencyScore);
    }

    public async Task<double> CalculateLoadBalancingScoreAsync(IEnumerable<ScheduledJob> jobs)
    {
        if (!jobs.Any()) return 100.0;

        // Calculate distribution across hours
        var hourlyDistribution = await CalculateHourlyDistributionAsync(jobs);

        if (hourlyDistribution.Count <= 1) return 100.0;

        var values = hourlyDistribution.Values.ToList();
        var average = values.Average();
        var variance = values.Sum(v => Math.Pow(v - average, 2)) / values.Count;
        var standardDeviation = Math.Sqrt(variance);

        // Lower standard deviation indicates better load balancing
        var maxPossibleStdDev = Math.Sqrt(Math.Pow(jobs.Count(), 2) / 24.0);
        var loadBalancingScore = Math.Max(0, 100.0 - (standardDeviation / maxPossibleStdDev * 100.0));

        return Math.Min(100.0, loadBalancingScore);
    }

    public async Task<IEnumerable<ScheduledJob>> RebalanceScheduleAsync(IEnumerable<ScheduledJob> jobs)
    {
        var jobsList = jobs.ToList();
        var hourlyDistribution = await CalculateHourlyDistributionAsync(jobsList);

        // Find overloaded hours (more than average + std dev)
        var averageJobsPerHour = jobsList.Count / 24.0;
        var threshold = averageJobsPerHour + Math.Sqrt(averageJobsPerHour);

        var overloadedHours = hourlyDistribution
            .Where(kvp => kvp.Value > threshold)
            .Select(kvp => kvp.Key)
            .ToList();

        // Redistribute jobs from overloaded hours
        foreach (var hour in overloadedHours)
        {
            var jobsInHour = jobsList
                .Where(j => j.ScheduledTime.Hour == hour)
                .OrderBy(j => j.Priority) // Move lower priority jobs first
                .ToList();

            var jobsToMove = jobsInHour.Skip((int)threshold).ToList();

            foreach (var job in jobsToMove)
            {
                var newTime = await FindLeastLoadedHourAsync(job, jobsList);
                job.ScheduledTime = newTime;
                job.StartTime = newTime;
                job.EndTime = newTime.AddMinutes(job.EstimatedDurationMinutes ?? 60);
            }
        }

        return jobsList;
    }

    public Task<TimeSpan> CalculateOptimalJobSpacingAsync(int scraperConfigurationId, IEnumerable<ScheduledJob> existingJobs)
    {
        var scraperJobs = existingJobs
            .Where(j => j.ScraperConfigurationId == scraperConfigurationId)
            .OrderBy(j => j.ScheduledTime)
            .ToList();

        if (scraperJobs.Count < 2)
            return Task.FromResult(TimeSpan.FromMinutes(30)); // Default spacing

        var spacings = new List<TimeSpan>();
        for (int i = 1; i < scraperJobs.Count; i++)
        {
            var spacing = scraperJobs[i].ScheduledTime - scraperJobs[i - 1].EndTime;
            if (spacing > TimeSpan.Zero)
                spacings.Add(spacing);
        }

        if (!spacings.Any())
            return Task.FromResult(TimeSpan.FromMinutes(30));

        // Return median spacing as optimal
        spacings.Sort();
        var medianIndex = spacings.Count / 2;
        return Task.FromResult(spacings[medianIndex]);
    }

    #endregion

}
