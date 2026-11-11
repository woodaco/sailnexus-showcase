using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Conflict Detection and Resolution

    public async Task<IEnumerable<ScheduleConflict>> DetectConflictsAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs)
    {
        var conflicts = new List<ScheduleConflict>();

        foreach (var existingJob in existingJobs.Where(j => j.Id != job.Id))
        {
            var conflict = await AnalyzeConflictAsync(job, existingJob);
            if (conflict != null)
            {
                conflicts.Add(conflict);
            }
        }

        return conflicts;
    }

    public async Task<ScheduleConflict?> AnalyzeConflictAsync(ScheduledJob primaryJob, ScheduledJob conflictingJob)
    {
        // Check for time overlap
        bool hasTimeOverlap = primaryJob.StartTime < conflictingJob.EndTime &&
                             primaryJob.EndTime > conflictingJob.StartTime;

        if (!hasTimeOverlap)
            return null;

        // Check for resource conflict (same scraper)
        bool hasResourceConflict = primaryJob.ScraperConfigurationId == conflictingJob.ScraperConfigurationId;

        var conflictType = hasResourceConflict ? ConflictType.ResourceConflict : ConflictType.TimeOverlap;
        var severity = await CalculateConflictSeverityAsync(new ScheduleConflict
        {
            PrimaryJobId = primaryJob.Id,
            ConflictingJobId = conflictingJob.Id,
            Type = conflictType,
            ConflictStartTime = MaxDateTime(primaryJob.StartTime, conflictingJob.StartTime),
            ConflictEndTime = MinDateTime(primaryJob.EndTime, conflictingJob.EndTime)
        });

        var conflict = new ScheduleConflict
        {
            PrimaryJobId = primaryJob.Id,
            ConflictingJobId = conflictingJob.Id,
            Type = conflictType,
            Severity = severity,
            ConflictStartTime = MaxDateTime(primaryJob.StartTime, conflictingJob.StartTime),
            ConflictEndTime = MinDateTime(primaryJob.EndTime, conflictingJob.EndTime),
            Message = GenerateConflictMessage(primaryJob, conflictingJob, conflictType),
            DetailedDescription = GenerateConflictDescription(primaryJob, conflictingJob, conflictType),
            ImpactScore = await CalculateConflictImpactScoreAsync(new ScheduleConflict { Type = conflictType }),
            DetectedDate = DateTime.UtcNow,
            CanAutoResolve = await CanAutoResolveConflictAsync(new ScheduleConflict { Type = conflictType, Severity = severity })
        };

        return conflict;
    }

    public Task<ConflictSeverity> CalculateConflictSeverityAsync(ScheduleConflict conflict)
    {
        var conflictDuration = conflict.ConflictEndTime - conflict.ConflictStartTime;
        var conflictMinutes = conflictDuration.TotalMinutes;

        // Base severity on conflict duration and type
        ConflictSeverity severity;
        switch (conflict.Type)
        {
            case ConflictType.ResourceConflict:
                if (conflictMinutes > 120) severity = ConflictSeverity.Critical;
                else if (conflictMinutes > 60) severity = ConflictSeverity.Major;
                else if (conflictMinutes > 30) severity = ConflictSeverity.Medium;
                else severity = ConflictSeverity.Minor;
                break;

            case ConflictType.TimeOverlap:
                if (conflictMinutes > 240) severity = ConflictSeverity.Major;
                else if (conflictMinutes > 120) severity = ConflictSeverity.Medium;
                else severity = ConflictSeverity.Minor;
                break;

            case ConflictType.DependencyConflict:
                severity = ConflictSeverity.Critical; // Dependencies are always critical
                break;

            default:
                severity = ConflictSeverity.Medium;
                break;
        }

        return Task.FromResult(severity);
    }

    public Task<double> CalculateConflictImpactScoreAsync(ScheduleConflict conflict)
    {
        double baseScore = conflict.Type switch
        {
            ConflictType.ResourceConflict => 80.0,
            ConflictType.TimeOverlap => 40.0,
            ConflictType.DependencyConflict => 100.0,
            _ => 50.0
        };

        double severityMultiplier = conflict.Severity switch
        {
            ConflictSeverity.Critical => 2.0,
            ConflictSeverity.Major => 1.5,
            ConflictSeverity.Medium => 1.0,
            ConflictSeverity.Minor => 0.5,
            _ => 1.0
        };

        return Task.FromResult(Math.Min(100.0, baseScore * severityMultiplier));
    }

    public Task<IEnumerable<string>> GenerateConflictResolutionSuggestionsAsync(ScheduleConflict conflict)
    {
        var suggestions = new List<string>();

        switch (conflict.Type)
        {
            case ConflictType.ResourceConflict:
                suggestions.Add("Reschedule one of the jobs to a different time slot");
                suggestions.Add("Reduce the duration of one or both jobs if possible");
                suggestions.Add("Use a different scraper configuration if available");
                suggestions.Add("Split the job into smaller, non-overlapping segments");
                break;

            case ConflictType.TimeOverlap:
                suggestions.Add("Adjust start times to eliminate overlap");
                suggestions.Add("Optimize job durations to create buffer time");
                suggestions.Add("Consider running jobs in parallel if resources allow");
                break;

            case ConflictType.DependencyConflict:
                suggestions.Add("Ensure dependent job runs after prerequisite completion");
                suggestions.Add("Add explicit dependency chains to job configuration");
                suggestions.Add("Consider combining dependent jobs into a single workflow");
                break;
        }

        return Task.FromResult<IEnumerable<string>>(suggestions);
    }

    public Task<bool> CanAutoResolveConflictAsync(ScheduleConflict conflict)
    {
        return Task.FromResult(conflict.Type == ConflictType.TimeOverlap &&
               conflict.Severity <= ConflictSeverity.Medium);
    }

    public async Task<string> AutoResolveConflictAsync(ScheduleConflict conflict, IEnumerable<ScheduledJob> allJobs)
    {
        if (!await CanAutoResolveConflictAsync(conflict))
            return "Cannot auto-resolve this type of conflict";

        var jobsList = allJobs.ToList();

        // Find the two conflicting jobs from the provided collection
        var primaryJob = jobsList.FirstOrDefault(j => j.Id == conflict.PrimaryJobId);
        var conflictingJob = jobsList.FirstOrDefault(j => j.Id == conflict.ConflictingJobId);

        if (primaryJob == null || conflictingJob == null)
            return "Cannot auto-resolve: one or both conflicting jobs not found in the provided job list";

        // Identify the lower-priority job to reschedule.
        // If priorities are equal, reschedule the one scheduled later (the conflicting job).
        var jobToMove = primaryJob.Priority < conflictingJob.Priority ? primaryJob : conflictingJob;
        var jobToKeep = jobToMove == primaryJob ? conflictingJob : primaryJob;

        // Find a new time slot that doesn't conflict with any other jobs
        var otherJobs = jobsList.Where(j => j.Id != jobToMove.Id).ToList();
        var newStartTime = await FindNextAvailableSlotAsync(jobToMove, otherJobs);

        var originalTime = jobToMove.ScheduledTime;
        var duration = TimeSpan.FromMinutes(jobToMove.EstimatedDurationMinutes ?? 60);

        // Actually update the job's schedule
        jobToMove.ScheduledTime = newStartTime;
        jobToMove.StartTime = newStartTime;
        jobToMove.EndTime = newStartTime.Add(duration);

        return $"Rescheduled job '{jobToMove.JobName}' (ID: {jobToMove.Id}, Priority: {jobToMove.Priority}) " +
               $"from {originalTime:yyyy-MM-dd HH:mm} to {newStartTime:yyyy-MM-dd HH:mm} " +
               $"to resolve conflict with job '{jobToKeep.JobName}' (ID: {jobToKeep.Id}, Priority: {jobToKeep.Priority})";
    }

    #endregion

}
