using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    public async Task<IEnumerable<ScheduledJob>> IdentifyJobsRequiringAttentionAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        return await PredictProblematicJobsAsync(jobs, executions);
    }

    public Task<IEnumerable<ScheduledJob>> DetectStaleJobsAsync(IEnumerable<ScheduledJob> jobs, TimeSpan threshold)
    {
        var cutoffTime = DateTime.UtcNow - threshold;
        return Task.FromResult(jobs.Where(j => j.LastModifiedDate < cutoffTime && j.Status == JobStatus.Running));
    }

    public async Task<IEnumerable<ScheduledJob>> DetectUnderperformingJobsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var underperformingJobs = new List<ScheduledJob>();

        foreach (var job in jobs)
        {
            var successRate = await CalculateJobSuccessRateAsync(job, executions);
            if (successRate < 80.0)
            {
                underperformingJobs.Add(job);
            }
        }

        return underperformingJobs;
    }

    public Task<bool> ShouldTriggerScheduleAlertAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> unresolvedConflicts)
    {
        var criticalConflicts = unresolvedConflicts.Count(c => c.Severity == ConflictSeverity.Critical);
        var failedJobs = jobs.Count(j => j.Status == JobStatus.Failed);
        var overdueJobs = jobs.Count(j => j.IsOverdue);

        return Task.FromResult(criticalConflicts > 0 || failedJobs > 5 || overdueJobs > 10);
    }

    public async Task<ScheduleHealthStatus> CalculateOverallHealthStatusAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> conflicts, IEnumerable<ScheduledJobExecution> recentExecutions)
    {
        return await AssessScheduleHealthAsync(jobs, conflicts);
    }

    // Advanced scheduling algorithms
}
