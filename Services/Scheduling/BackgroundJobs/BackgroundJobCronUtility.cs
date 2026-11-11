using NCrontab;
using System.Linq.Expressions;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Shared cron + expression helpers used by the segregated background-job
/// services. Pure static helpers; no state.
/// </summary>
internal static class BackgroundJobCronUtility
{
    private const int CronPartsWithSeconds = 6;

    public static string ExtractMethodName<T>(Expression<Func<T, Task>> methodCall)
    {
        if (methodCall.Body is MethodCallExpression methodCallExpression)
        {
            return methodCallExpression.Method.Name;
        }
        return "Unknown";
    }

    public static bool IsValidCronExpression(string cronExpression)
    {
        if (string.IsNullOrWhiteSpace(cronExpression))
        {
            return false;
        }

        try
        {
            var parts = cronExpression.Trim().Split(' ');
            var options = parts.Length == CronPartsWithSeconds
                ? new CrontabSchedule.ParseOptions { IncludingSeconds = true }
                : new CrontabSchedule.ParseOptions { IncludingSeconds = false };

            CrontabSchedule.Parse(cronExpression, options);
            return true;
        }
        catch (CrontabException)
        {
            return false;
        }
    }

    public static DateTime? GetNextExecutionTime(string cronExpression, TimeZoneInfo timeZone, ILogger logger)
    {
        try
        {
            var parts = cronExpression.Trim().Split(' ');
            var options = parts.Length == CronPartsWithSeconds
                ? new CrontabSchedule.ParseOptions { IncludingSeconds = true }
                : new CrontabSchedule.ParseOptions { IncludingSeconds = false };

            var schedule = CrontabSchedule.Parse(cronExpression, options);
            var now = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, timeZone);
            var nextOccurrence = schedule.GetNextOccurrence(now);

            return TimeZoneInfo.ConvertTimeToUtc(nextOccurrence, timeZone);
        }
        catch (CrontabException ex)
        {
            logger.LogWarning(ex, "Failed to parse cron expression: {CronExpression}", cronExpression);
            return null;
        }
    }
}
