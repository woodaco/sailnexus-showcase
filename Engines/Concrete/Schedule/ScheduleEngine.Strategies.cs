using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    public async Task<IEnumerable<ScheduledJob>> ImplementFirstFitSchedulingAsync(IEnumerable<ScheduledJob> jobs)
    {
        var jobsList = jobs.OrderByDescending(j => j.Priority).ThenBy(j => j.ScheduledTime).ToList();
        var scheduledJobs = new List<ScheduledJob>();

        foreach (var job in jobsList)
        {
            var earliestStart = job.ScheduledTime;
            var duration = TimeSpan.FromMinutes(job.EstimatedDurationMinutes ?? 60);
            var conflicts = true;
            var attempts = 0;
            const int maxAttempts = 48; // Try up to 48 hours ahead

            while (conflicts && attempts < maxAttempts)
            {
                var tempJob = new ScheduledJob
                {
                    Id = job.Id,
                    ScraperConfigurationId = job.ScraperConfigurationId,
                    StartTime = earliestStart,
                    EndTime = earliestStart.Add(duration),
                    ScheduledTime = earliestStart
                };

                var jobConflicts = await DetectConflictsAsync(tempJob, scheduledJobs);
                if (!jobConflicts.Any())
                {
                    tempJob.Priority = job.Priority;
                    tempJob.Status = job.Status;
                    tempJob.Description = job.Description;
                    tempJob.RecurrenceType = job.RecurrenceType;
                    tempJob.CronExpression = job.CronExpression;
                    scheduledJobs.Add(tempJob);
                    conflicts = false;
                }
                else
                {
                    earliestStart = earliestStart.AddHours(1);
                    attempts++;
                }
            }

            // If couldn't find slot, add with original time
            if (conflicts)
            {
                scheduledJobs.Add(job);
            }
        }

        return scheduledJobs;
    }

    public async Task<IEnumerable<ScheduledJob>> ImplementBestFitSchedulingAsync(IEnumerable<ScheduledJob> jobs)
    {
        var jobsList = jobs.OrderByDescending(j => j.Priority).ThenBy(j => j.EstimatedDurationMinutes ?? 60).ToList();
        var scheduledJobs = new List<ScheduledJob>();

        foreach (var job in jobsList)
        {
            var duration = TimeSpan.FromMinutes(job.EstimatedDurationMinutes ?? 60);
            var bestSlot = await FindBestTimeSlotAsync(job, scheduledJobs, duration);

            var optimizedJob = new ScheduledJob
            {
                Id = job.Id,
                ScraperConfigurationId = job.ScraperConfigurationId,
                StartTime = bestSlot,
                EndTime = bestSlot.Add(duration),
                ScheduledTime = bestSlot,
                Priority = job.Priority,
                Status = job.Status,
                Description = job.Description,
                RecurrenceType = job.RecurrenceType,
                CronExpression = job.CronExpression,
                EstimatedDurationMinutes = job.EstimatedDurationMinutes
            };

            scheduledJobs.Add(optimizedJob);
        }

        return scheduledJobs;
    }

    public async Task<IEnumerable<ScheduledJob>> ImplementPrioritySchedulingAsync(IEnumerable<ScheduledJob> jobs)
    {
        var prioritizedJobs = jobs.OrderByDescending(j => j.Priority).ThenBy(j => j.ScheduledTime).ToList();
        var scheduledJobs = new List<ScheduledJob>();

        foreach (var job in prioritizedJobs)
        {
            var duration = TimeSpan.FromMinutes(job.EstimatedDurationMinutes ?? 60);
            var optimalTime = job.ScheduledTime;

            // Higher priority jobs get preference for their requested time
            if (job.Priority >= JobPriority.High)
            {
                // Check if requested time conflicts with lower priority jobs
                var conflictingJobs = scheduledJobs.Where(sj =>
                    sj.StartTime < job.EndTime &&
                    sj.EndTime > job.StartTime &&
                    sj.ScraperConfigurationId == job.ScraperConfigurationId &&
                    sj.Priority < job.Priority).ToList();

                // Reschedule conflicting lower priority jobs
                foreach (var conflictingJob in conflictingJobs)
                {
                    var newTime = await FindNextAvailableSlotAsync(conflictingJob, scheduledJobs.Except(new[] { conflictingJob }));
                    conflictingJob.ScheduledTime = newTime;
                    conflictingJob.StartTime = newTime;
                    conflictingJob.EndTime = newTime.Add(TimeSpan.FromMinutes(conflictingJob.EstimatedDurationMinutes ?? 60));
                }
            }
            else
            {
                // Lower priority jobs find available slots
                optimalTime = await OptimizeJobSchedulingTimeAsync(job, scheduledJobs);
            }

            var prioritizedJob = new ScheduledJob
            {
                Id = job.Id,
                ScraperConfigurationId = job.ScraperConfigurationId,
                StartTime = optimalTime,
                EndTime = optimalTime.Add(duration),
                ScheduledTime = optimalTime,
                Priority = job.Priority,
                Status = job.Status,
                Description = job.Description,
                RecurrenceType = job.RecurrenceType,
                CronExpression = job.CronExpression,
                EstimatedDurationMinutes = job.EstimatedDurationMinutes
            };

            scheduledJobs.Add(prioritizedJob);
        }

        return scheduledJobs.OrderBy(j => j.ScheduledTime);
    }

    public Task<IEnumerable<ScheduledJob>> ImplementRoundRobinSchedulingAsync(IEnumerable<ScheduledJob> jobs)
    {
        var jobsList = jobs.ToList();
        var scraperGroups = jobsList.Where(j => j.ScraperConfigurationId.HasValue).GroupBy(j => j.ScraperConfigurationId!.Value).ToList();
        var scheduledJobs = new List<ScheduledJob>();
        var scraperQueues = scraperGroups.ToDictionary(g => g.Key, g => new Queue<ScheduledJob>(g.OrderBy(j => j.Priority)));
        var scraperNextSlot = scraperGroups.ToDictionary(g => g.Key, g => DateTime.UtcNow.Date.AddHours(9)); // Start at 9 AM

        // Round-robin scheduling across scrapers
        while (scraperQueues.Values.Any(q => q.Count > 0))
        {
            foreach (var scraperId in scraperQueues.Keys.ToList())
            {
                if (scraperQueues[scraperId].Count > 0)
                {
                    var job = scraperQueues[scraperId].Dequeue();
                    var duration = TimeSpan.FromMinutes(job.EstimatedDurationMinutes ?? 60);
                    var scheduledTime = scraperNextSlot[scraperId];

                    var scheduledJob = new ScheduledJob
                    {
                        Id = job.Id,
                        ScraperConfigurationId = job.ScraperConfigurationId,
                        StartTime = scheduledTime,
                        EndTime = scheduledTime.Add(duration),
                        ScheduledTime = scheduledTime,
                        Priority = job.Priority,
                        Status = job.Status,
                        Description = job.Description,
                        RecurrenceType = job.RecurrenceType,
                        CronExpression = job.CronExpression,
                        EstimatedDurationMinutes = job.EstimatedDurationMinutes
                    };

                    scheduledJobs.Add(scheduledJob);

                    // Update next available slot for this scraper (add buffer time)
                    scraperNextSlot[scraperId] = scheduledTime.Add(duration).AddMinutes(15);
                }
            }
        }

        return Task.FromResult<IEnumerable<ScheduledJob>>(scheduledJobs.OrderBy(j => j.ScheduledTime));
    }

    public async Task<Dictionary<int, IEnumerable<ScheduledJob>>> DistributeJobsAcrossScrapersAsync(IEnumerable<ScheduledJob> jobs)
    {
        // Only distribute scraper jobs (exclude system jobs which have null ScraperConfigurationId)
        var jobsList = jobs.Where(j => j.ScraperConfigurationId.HasValue).ToList();
        var availableScrapers = jobsList.Select(j => j.ScraperConfigurationId!.Value).Distinct().ToList();
        var distribution = new Dictionary<int, List<ScheduledJob>>();

        // Initialize distribution
        foreach (var scraperId in availableScrapers)
        {
            distribution[scraperId] = new List<ScheduledJob>();
        }

        // Sort jobs by priority and estimated duration
        var sortedJobs = jobsList.OrderByDescending(j => j.Priority).ThenByDescending(j => j.EstimatedDurationMinutes ?? 60).ToList();

        foreach (var job in sortedJobs)
        {
            // Find the scraper with least current load
            var scraperLoads = new Dictionary<int, double>();

            foreach (var scraperId in availableScrapers)
            {
                var scraperJobs = distribution[scraperId];
                var totalDuration = scraperJobs.Sum(j => j.EstimatedDurationMinutes ?? 60);
                var jobCount = scraperJobs.Count;

                // Calculate load score considering both duration and job count
                scraperLoads[scraperId] = totalDuration + (jobCount * 30); // 30 min overhead per job
            }

            // Assign to least loaded scraper
            var targetScraperId = scraperLoads.MinBy(kvp => kvp.Value).Key;

            // Calculate optimal scheduling time for this scraper
            var existingJobs = distribution[targetScraperId];
            var optimalTime = await CalculateNextAvailableSlotForScraperAsync(targetScraperId, existingJobs);

            var distributedJob = new ScheduledJob
            {
                Id = job.Id,
                ScraperConfigurationId = targetScraperId,
                StartTime = optimalTime,
                EndTime = optimalTime.AddMinutes(job.EstimatedDurationMinutes ?? 60),
                ScheduledTime = optimalTime,
                Priority = job.Priority,
                Status = job.Status,
                Description = job.Description,
                RecurrenceType = job.RecurrenceType,
                CronExpression = job.CronExpression,
                EstimatedDurationMinutes = job.EstimatedDurationMinutes
            };

            distribution[targetScraperId].Add(distributedJob);
        }

        return distribution.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.AsEnumerable());
    }

    // Retry and recovery logic
}
