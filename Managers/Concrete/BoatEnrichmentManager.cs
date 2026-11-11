#nullable enable
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Enrichment;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;

namespace SailNexus.Managers.Concrete;

public sealed class BoatEnrichmentManager : IBoatEnrichmentManager
{
    private readonly SailboatNexusContext _db;
    private readonly IEnrichmentJobStore _store;
    private readonly IEnrichmentBroadcaster _broadcaster;
    private readonly IBackgroundJobClient _hangfire;
    private readonly ILogger<BoatEnrichmentManager> _logger;

    public BoatEnrichmentManager(
        SailboatNexusContext db,
        IEnrichmentJobStore store,
        IEnrichmentBroadcaster broadcaster,
        IBackgroundJobClient hangfire,
        ILogger<BoatEnrichmentManager> logger)
    {
        _db = db;
        _store = store;
        _broadcaster = broadcaster;
        _hangfire = hangfire;
        _logger = logger;
    }

    public async Task<BoatEnrichmentJobDto> StartAsync(
        StartEnrichmentRunRequest req, int userId, CancellationToken ct)
    {
        ValidateRequest(req);

        var existing = await _store.FindDuplicateAsync(req, ct);
        if (existing is not null)
        {
            if (!req.ForceRefresh)
            {
                throw new InvalidOperationException(
                    $"enrichment job {existing.Id} is already active for this target (status={existing.Status})");
            }
            existing.Status = EnrichmentStatus.Cancelled;
            existing.CompletedUtc = DateTime.UtcNow;
            existing.ModerationNotes = $"superseded by force-refresh from user {userId}";
            await _store.SaveAsync(existing, ct);
            await _broadcaster.BroadcastAsync(existing, ct);
        }

        var job = new BoatEnrichmentJob
        {
            Scope = req.Scope,
            BoatId = req.BoatId,
            BoatListingId = req.BoatListingId,
            Make = req.Make,
            Model = req.Model,
            Year = req.Year,
            Priority = req.Priority,
            Status = EnrichmentStatus.Pending,
            ForceRefresh = req.ForceRefresh,
            // W4-5: persist requester so the broadcaster can route progress
            // updates to the User_{id} SignalR group rather than spraying every
            // job to all Admins.
            RequestedByUserId = userId,
            ModerationNotes = $"started by user {userId}",
            CreatedUtc = DateTime.UtcNow,
        };

        await _store.CreateAsync(job, ct);

        if (req.Scope is EnrichmentScope.Model or EnrichmentScope.Fleet)
        {
            await FanOutAsync(job, ct);
        }
        else
        {
            job.Status = EnrichmentStatus.Queued;
            await _store.SaveAsync(job, ct);
            _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
        }

        await _broadcaster.BroadcastAsync(job, ct);
        return ToDto(job);
    }

    private async Task FanOutAsync(BoatEnrichmentJob parent, CancellationToken ct)
    {
        IQueryable<int> q = _db.Boats.AsNoTracking().Select(b => b.Id);
        if (parent.Scope == EnrichmentScope.Model)
        {
            q = _db.Boats.AsNoTracking()
                .Where(b => b.Make == parent.Make && b.Model == parent.Model)
                .Select(b => b.Id);
        }
        var boatIds = await q.ToListAsync(ct);

        foreach (var id in boatIds)
        {
            var child = new BoatEnrichmentJob
            {
                Scope = EnrichmentScope.SingleBoat,
                BoatId = id,
                ParentJobId = parent.Id,
                Priority = parent.Priority,
                Status = EnrichmentStatus.Queued,
                ForceRefresh = parent.ForceRefresh,
                // W4-5: inherit the parent's requester so fan-out child
                // progress lands in the same User SignalR group.
                RequestedByUserId = parent.RequestedByUserId,
                CreatedUtc = DateTime.UtcNow,
            };
            _db.BoatEnrichmentJobs.Add(child);
            await _db.SaveChangesAsync(ct);
            _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(child.Id, CancellationToken.None));
        }

        parent.Status = EnrichmentStatus.Running;
        parent.StartedUtc = DateTime.UtcNow;
        await _store.SaveAsync(parent, ct);
    }

    public async Task<BoatEnrichmentJobDto?> GetAsync(int jobId, CancellationToken ct)
    {
        var job = await _store.LoadAsync(jobId, ct);
        return job is null ? null : ToDto(job);
    }

    public async Task<PagedResult<BoatEnrichmentJobDto>> ListAsync(
        EnrichmentJobFilter filter, CancellationToken ct)
    {
        var (items, total) = await _store.QueryAsync(filter, ct);
        return PagedResult<BoatEnrichmentJobDto>.Create(
            items.Select(ToDto).ToList(), total, filter.Page, filter.PageSize);
    }

    public async Task<BoatEnrichmentJobDto> ApproveAsync(
        int jobId, int matchId, int userId, string? notes, CancellationToken ct)
    {
        var job = await RequireJobAsync(jobId, ct);
        if (job.Status != EnrichmentStatus.AwaitingModeration)
        {
            throw new InvalidOperationException(
                $"job {jobId} is not awaiting moderation (status={job.Status})");
        }
        var match = job.Matches.FirstOrDefault(m => m.Id == matchId)
            ?? throw new InvalidOperationException($"match {matchId} not found on job {jobId}");

        job.SelectedMatchId = match.Id;
        job.Moderation = ModerationStatus.Approved;
        job.ModeratedByUserId = userId;
        job.ModerationNotes = notes;
        job.Status = EnrichmentStatus.Queued;
        job.CurrentStage = EnrichmentStage.Persistence;
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);

        _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
        return ToDto(job);
    }

    public async Task<BoatEnrichmentJobDto> RejectAsync(
        int jobId, int userId, string reason, CancellationToken ct)
    {
        var job = await RequireJobAsync(jobId, ct);
        job.Moderation = ModerationStatus.Rejected;
        job.ModeratedByUserId = userId;
        job.ModerationNotes = reason;
        job.Status = EnrichmentStatus.Cancelled;
        job.CompletedUtc = DateTime.UtcNow;
        job.FailureReason = $"rejected: {reason}";
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);
        return ToDto(job);
    }

    public async Task<BoatEnrichmentJobDto> CancelAsync(int jobId, int userId, CancellationToken ct)
    {
        var job = await RequireJobAsync(jobId, ct);
        if (job.Status is EnrichmentStatus.Completed or EnrichmentStatus.Cancelled)
            return ToDto(job);
        job.Status = EnrichmentStatus.Cancelled;
        job.CompletedUtc = DateTime.UtcNow;
        job.ModerationNotes = $"cancelled by user {userId}";
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);
        return ToDto(job);
    }

    public async Task<BoatEnrichmentJobDto> RetryAsync(int jobId, int userId, CancellationToken ct)
    {
        var job = await RequireJobAsync(jobId, ct);
        if (job.Status is not (EnrichmentStatus.Failed or EnrichmentStatus.DeadLettered or EnrichmentStatus.Cancelled))
            throw new InvalidOperationException($"job {jobId} not in a retryable terminal state (status={job.Status})");

        job.Status = EnrichmentStatus.Queued;
        job.AttemptCount = 0;
        job.FailureReason = null;
        job.CompletedUtc = null;
        job.CurrentStage = null;
        job.CorrelationId = null;
        job.ModerationNotes = $"retried by user {userId}";
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);
        _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
        return ToDto(job);
    }

    public async Task<PagedResult<DlqJobDto>> ListDeadLetteredAsync(
        int page, int pageSize, CancellationToken ct)
    {
        var p = Math.Max(1, page);
        var size = Math.Clamp(pageSize <= 0 ? 25 : pageSize, 1, 200);

        var baseQuery = _db.BoatEnrichmentJobs.AsNoTracking()
            .Where(j => j.Status == EnrichmentStatus.DeadLettered);

        var total = await baseQuery.CountAsync(ct);

        var items = await baseQuery
            .OrderByDescending(j => j.CompletedUtc ?? j.CreatedUtc)
            .Skip((p - 1) * size)
            .Take(size)
            .Select(j => new DlqJobDto(
                j.Id,
                j.Scope,
                j.BoatId,
                j.BoatListingId,
                j.Make,
                j.Model,
                j.Year,
                j.ParentJobId,
                j.Priority,
                j.CurrentStage,
                j.CreatedUtc,
                j.StartedUtc,
                j.CompletedUtc,
                j.AttemptCount,
                j.MaxAttempts,
                j.FailureReason))
            .ToListAsync(ct);

        return PagedResult<DlqJobDto>.Create(items, total, p, size);
    }

    public async Task<DlqReplayResultDto> ReplayDeadLetteredAsync(int jobId, int userId, CancellationToken ct)
    {
        var job = await RequireJobAsync(jobId, ct);
        if (job.Status != EnrichmentStatus.DeadLettered)
        {
            throw new InvalidOperationException(
                $"job {jobId} is not dead-lettered (status={job.Status}); use POST jobs/{{id}}/retry for other terminal states");
        }

        job.Status = EnrichmentStatus.Queued;
        job.AttemptCount = 0;
        job.FailureReason = null;
        job.CompletedUtc = null;
        job.CurrentStage = null;
        job.CorrelationId = null;
        job.ModerationNotes = $"DLQ replay by user {userId}";
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);
        _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));

        _logger.LogInformation(
            "DLQ replay: job {JobId} requeued by user {UserId}", job.Id, userId);

        return new DlqReplayResultDto(
            JobId: job.Id,
            Status: job.Status,
            AttemptCount: job.AttemptCount,
            Message: $"Enrichment job {job.Id} replayed from DLQ");
    }

    public async Task<EnrichmentStatsDto> GetStatsAsync(DateTime from, DateTime to, CancellationToken ct)
    {
        var jobs = await _db.BoatEnrichmentJobs.AsNoTracking()
            .Where(j => j.CreatedUtc >= from && j.CreatedUtc <= to)
            .Select(j => new { j.Status, j.Scope, j.StartedUtc, j.CompletedUtc })
            .ToListAsync(ct);

        var byStatus = jobs.GroupBy(j => j.Status).ToDictionary(g => g.Key, g => g.Count());
        var byScope = jobs.GroupBy(j => j.Scope).ToDictionary(g => g.Key, g => g.Count());
        var total = jobs.Count;
        var completed = byStatus.GetValueOrDefault(EnrichmentStatus.Completed, 0);
        var successRate = total == 0 ? 0.0 : (double)completed / total;
        var durations = jobs
            .Where(j => j.StartedUtc is not null && j.CompletedUtc is not null)
            .Select(j => (j.CompletedUtc!.Value - j.StartedUtc!.Value).TotalSeconds)
            .ToList();
        var avgDuration = durations.Count == 0 ? 0 : durations.Average();

        return new EnrichmentStatsDto(
            From: from,
            To: to,
            TotalJobs: total,
            ByStatus: byStatus,
            ByScope: byScope,
            SuccessRate: successRate,
            AverageDurationSeconds: avgDuration,
            DeadLetterCount: byStatus.GetValueOrDefault(EnrichmentStatus.DeadLettered, 0));
    }

    private async Task<BoatEnrichmentJob> RequireJobAsync(int jobId, CancellationToken ct)
    {
        var job = await _store.LoadAsync(jobId, ct);
        return job ?? throw new KeyNotFoundException($"enrichment job {jobId} not found");
    }

    private static void ValidateRequest(StartEnrichmentRunRequest req)
    {
        switch (req.Scope)
        {
            case EnrichmentScope.SingleBoat:
                if (req.BoatId is null && (string.IsNullOrWhiteSpace(req.Make) || string.IsNullOrWhiteSpace(req.Model)))
                    throw new ArgumentException("SingleBoat requires BoatId or Make+Model");
                break;
            case EnrichmentScope.Listing:
                if (req.BoatListingId is null)
                    throw new ArgumentException("Listing scope requires BoatListingId");
                break;
            case EnrichmentScope.Model:
                if (string.IsNullOrWhiteSpace(req.Make) || string.IsNullOrWhiteSpace(req.Model))
                    throw new ArgumentException("Model scope requires Make + Model");
                break;
            case EnrichmentScope.Fleet:
                break;
            default:
                throw new ArgumentException($"unknown scope {req.Scope}");
        }
    }

    private static BoatEnrichmentJobDto ToDto(BoatEnrichmentJob j) => new(
        Id: j.Id,
        Scope: j.Scope,
        BoatId: j.BoatId,
        BoatListingId: j.BoatListingId,
        Make: j.Make,
        Model: j.Model,
        Year: j.Year,
        ParentJobId: j.ParentJobId,
        Status: j.Status,
        Priority: j.Priority,
        CurrentStage: j.CurrentStage,
        Moderation: j.Moderation,
        ModeratedByUserId: j.ModeratedByUserId,
        ModerationNotes: j.ModerationNotes,
        CreatedUtc: j.CreatedUtc,
        StartedUtc: j.StartedUtc,
        CompletedUtc: j.CompletedUtc,
        AttemptCount: j.AttemptCount,
        MaxAttempts: j.MaxAttempts,
        FailureReason: j.FailureReason,
        IsRetryable: j.IsRetryable,
        SelectedMatchId: j.SelectedMatchId,
        CorrelationId: j.CorrelationId,
        MatchCount: j.Matches.Count);
}
