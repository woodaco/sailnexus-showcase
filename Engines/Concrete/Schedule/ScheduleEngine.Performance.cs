using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Performance Analysis and Prediction

    public Task<double> CalculateJobSuccessRateAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> executions)
    {
        if (job.TotalExecutions > 0)
            return Task.FromResult(job.SuccessRate);

        var jobExecutions = executions.Where(e => e.ScheduledJobId == job.Id).ToList();
        if (!jobExecutions.Any())
            return Task.FromResult(100.0); // No executions yet, assume success

        var successCount = jobExecutions.Count(e => e.Status == JobStatus.Completed);
        return Task.FromResult((double)successCount / jobExecutions.Count * 100.0);
    }

    public Task<ScheduleHealthStatus> AssessScheduleHealthAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> conflicts)
    {
        if (!jobs.Any()) return Task.FromResult(ScheduleHealthStatus.Excellent);

        var totalJobs = jobs.Count();
        var failedJobs = jobs.Count(j => j.Status == JobStatus.Failed);
        var overdueJobs = jobs.Count(j => j.IsOverdue);
        var unresolvedConflicts = conflicts.Count(c => !c.IsResolved);

        var failureRate = (double)failedJobs / totalJobs;
        var overdueRate = (double)overdueJobs / totalJobs;
        var conflictRate = (double)unresolvedConflicts / totalJobs;

        if (failureRate > 0.3 || overdueRate > 0.2 || conflictRate > 0.15)
            return Task.FromResult(ScheduleHealthStatus.Critical);
        if (failureRate > 0.2 || overdueRate > 0.15 || conflictRate > 0.1)
            return Task.FromResult(ScheduleHealthStatus.Poor);
        if (failureRate > 0.1 || overdueRate > 0.1 || conflictRate > 0.05)
            return Task.FromResult(ScheduleHealthStatus.Fair);
        if (failureRate > 0.05 || overdueRate > 0.05 || conflictRate > 0.02)
            return Task.FromResult(ScheduleHealthStatus.Good);

        return Task.FromResult(ScheduleHealthStatus.Excellent);
    }

    public Task<double> CalculateSystemCapacityUtilizationAsync(IEnumerable<ScheduledJob> jobs, DateTime fromDate, DateTime toDate)
    {
        var relevantJobs = jobs.Where(j => j.ScheduledTime >= fromDate && j.ScheduledTime <= toDate);
        var totalScheduledMinutes = relevantJobs.Sum(j => j.EstimatedDurationMinutes ?? 60);
        var totalAvailableMinutes = (toDate - fromDate).TotalMinutes;

        return Task.FromResult(totalAvailableMinutes > 0 ? Math.Min(100.0, (totalScheduledMinutes / totalAvailableMinutes) * 100.0) : 0.0);
    }

    public async Task<IEnumerable<ScheduledJob>> PredictProblematicJobsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var problematicJobs = new List<ScheduledJob>();

        foreach (var job in jobs)
        {
            var jobExecutions = executions.Where(e => e.ScheduledJobId == job.Id).ToList();
            var successRate = await CalculateJobSuccessRateAsync(job, jobExecutions);

            if (successRate < 70.0 || job.RetryCount > 2 || job.IsOverdue)
            {
                problematicJobs.Add(job);
            }
        }

        return problematicJobs;
    }

    public Task<Dictionary<string, double>> CalculatePerformanceMetricsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions)
    {
        var metrics = new Dictionary<string, double>();
        var jobsList = jobs.ToList();
        var executionsList = executions.ToList();

        if (!jobsList.Any())
        {
            return Task.FromResult(new Dictionary<string, double>
            {
                ["TotalJobs"] = 0,
                ["OverallSuccessRate"] = 100.0,
                ["AverageExecutionTime"] = 0,
                ["SystemCapacityUtilization"] = 0
            });
        }

        metrics["TotalJobs"] = jobsList.Count;
        metrics["CompletedJobs"] = jobsList.Count(j => j.Status == JobStatus.Completed);
        metrics["FailedJobs"] = jobsList.Count(j => j.Status == JobStatus.Failed);
        metrics["RunningJobs"] = jobsList.Count(j => j.Status == JobStatus.Running);

        var totalExecutions = jobsList.Sum(j => j.TotalExecutions);
        var totalSuccessful = jobsList.Sum(j => j.TotalSuccessfulExecutions);
        metrics["OverallSuccessRate"] = totalExecutions > 0 ? (double)totalSuccessful / totalExecutions * 100.0 : 100.0;

        var completedExecutions = executionsList.Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue);
        if (completedExecutions.Any())
        {
            metrics["AverageExecutionTime"] = completedExecutions.Average(e => e.DurationSeconds!.Value);
            metrics["MedianExecutionTime"] = GetMedian(completedExecutions.Select(e => e.DurationSeconds!.Value).OrderBy(x => x));
        }
        else
        {
            metrics["AverageExecutionTime"] = 0;
            metrics["MedianExecutionTime"] = 0;
        }

        return Task.FromResult(metrics);
    }

    public Task<double> PredictJobFailureProbabilityAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions)
    {
        var jobExecutions = historicalExecutions.Where(e => e.ScheduledJobId == job.Id).OrderByDescending(e => e.StartedAt).Take(10);

        if (!jobExecutions.Any())
            return Task.FromResult(0.1); // Low probability for jobs with no history

        var failureCount = jobExecutions.Count(e => e.Status == JobStatus.Failed);
        var recentFailureProbability = (double)failureCount / jobExecutions.Count();

        // Weight recent failures more heavily
        var recentExecutions = jobExecutions.Take(3);
        if (recentExecutions.Any())
        {
            var recentFailures = recentExecutions.Count(e => e.Status == JobStatus.Failed);
            var recentFailureRate = (double)recentFailures / recentExecutions.Count();
            recentFailureProbability = (recentFailureProbability + recentFailureRate * 2) / 3; // Weight recent 2:1
        }

        return Task.FromResult(Math.Min(1.0, recentFailureProbability));
    }

    #endregion

}
