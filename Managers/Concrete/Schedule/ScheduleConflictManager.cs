using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Conflict detection and resolution for scheduled jobs (god-class split,
/// T-0688 — formerly the public surface of <c>ScheduleManager.Conflicts.cs</c>).
/// </summary>
public class ScheduleConflictManager : IScheduleConflictManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly ILogger<ScheduleConflictManager> _logger;

    public ScheduleConflictManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        ILogger<ScheduleConflictManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _logger = logger;
    }

    public async Task<IEnumerable<ScheduleConflictDto>> GetConflictsAsync(bool includeResolved = false, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting conflicts, includeResolved={IncludeResolved}", includeResolved);
        var conflicts = await _scheduleRepository.GetConflictsAsync(includeResolved);
        return conflicts.Select(ScheduleMapping.MapConflictToDto);
    }

    public async Task<IEnumerable<ScheduleConflictDto>> GetConflictsForJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting conflicts for job {JobId}", scheduledJobId);
        var conflicts = await _scheduleRepository.GetConflictsForJobAsync(scheduledJobId);
        return conflicts.Select(ScheduleMapping.MapConflictToDto);
    }

    public async Task<IEnumerable<ScheduleConflictDto>> DetectConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Detecting conflicts for job {JobId}", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null)
        {
            throw new ArgumentException("Scheduled job not found");
        }

        var existingJobs = (await GetAllActiveJobsAsync()).Where(j => j.Id != scheduledJobId);
        var conflicts = await _scheduleEngine.DetectConflictsAsync(job, existingJobs);

        // Store detected conflicts
        foreach (var conflict in conflicts)
        {
            await _scheduleRepository.CreateConflictAsync(conflict);
        }

        return conflicts.Select(ScheduleMapping.MapConflictToDto);
    }

    public async Task<bool> HasConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        var conflicts = await GetConflictsForJobAsync(scheduledJobId, cancellationToken);
        return conflicts.Any(c => !c.IsResolved);
    }

    public async Task ResolveConflictAsync(int conflictId, string resolutionMethod, string? notes = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Resolving conflict {ConflictId} using method {ResolutionMethod}",
            conflictId, resolutionMethod);

        var conflicts = await _scheduleRepository.GetConflictsAsync(true);
        var conflict = conflicts.FirstOrDefault(c => c.Id == conflictId);
        if (conflict == null)
        {
            throw new ArgumentException("Conflict not found");
        }

        conflict.IsResolved = true;
        conflict.ResolvedDate = DateTime.UtcNow;
        conflict.ResolutionMethod = resolutionMethod;
        conflict.ResolutionNotes = notes;

        await _scheduleRepository.UpdateConflictAsync(conflict);

        _logger.LogInformation("Resolved conflict {ConflictId}", conflictId);
    }

    public async Task<bool> AutoResolveConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Attempting auto-resolution for job {JobId} conflicts", scheduledJobId);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null) return false;

        var existingJobs = (await GetAllActiveJobsAsync()).Where(j => j.Id != scheduledJobId);
        var conflicts = await _scheduleEngine.DetectConflictsAsync(job, existingJobs);

        var resolvedCount = 0;
        foreach (var conflict in conflicts)
        {
            var canAutoResolve = await _scheduleEngine.CanAutoResolveConflictAsync(conflict);
            if (canAutoResolve)
            {
                var resolution = await _scheduleEngine.AutoResolveConflictAsync(conflict, existingJobs);

                conflict.IsResolved = true;
                conflict.ResolvedDate = DateTime.UtcNow;
                conflict.ResolutionMethod = "Automatic";
                conflict.ResolutionNotes = resolution;

                await _scheduleRepository.UpdateConflictAsync(conflict);
                resolvedCount++;
            }
        }

        _logger.LogInformation("Auto-resolved {ResolvedCount} of {TotalCount} conflicts for job {JobId}",
            resolvedCount, conflicts.Count(), scheduledJobId);

        return resolvedCount > 0;
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
