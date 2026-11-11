#nullable enable
using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Concrete;
using SailNexus.Services.Enrichment.Stages;

namespace SailNexus.Services.Enrichment;

public sealed class BoatEnrichmentPipeline : IBoatEnrichmentPipeline
{
    private readonly IReadOnlyList<IEnrichmentStage> _stages;
    private readonly IEnrichmentJobStore _store;
    private readonly IEnrichmentBroadcaster _broadcaster;
    private readonly EnrichmentMetrics _metrics;
    private readonly SailboatNexusContext _db;
    private readonly IEnrichmentStageRunRepository _stageRuns;
    private readonly ILogger<BoatEnrichmentPipeline> _logger;

    public BoatEnrichmentPipeline(
        IEnumerable<IEnrichmentStage> stages,
        IEnrichmentJobStore store,
        IEnrichmentBroadcaster broadcaster,
        EnrichmentMetrics metrics,
        SailboatNexusContext db,
        IEnrichmentStageRunRepository stageRuns,
        ILogger<BoatEnrichmentPipeline> logger)
    {
        _stages = stages.OrderBy(s => (int)s.Stage).ToList();
        _store = store;
        _broadcaster = broadcaster;
        _metrics = metrics;
        _db = db;
        _stageRuns = stageRuns;
        _logger = logger;
    }

    public Task<EnrichmentResult> ExecuteAsync(int jobId, CancellationToken ct) =>
        RunAsync(jobId, resumePayload: null, ct);

    public Task<EnrichmentResult> ResumeAsync(int jobId, EnrichmentResultPayload payload, CancellationToken ct) =>
        RunAsync(jobId, resumePayload: payload, ct);

    private async Task<EnrichmentResult> RunAsync(int jobId, EnrichmentResultPayload? resumePayload, CancellationToken ct)
    {
        var job = await _store.LoadAsync(jobId, ct);
        if (job is null)
        {
            return new EnrichmentResult.Failed(jobId, EnrichmentStage.SpecResolution, "job not found", Retryable: false);
        }

        if (job.Status is EnrichmentStatus.Completed or EnrichmentStatus.Cancelled or EnrichmentStatus.DeadLettered)
        {
            _logger.LogInformation("job {JobId} already in terminal state {Status}", jobId, job.Status);
            return job.Status == EnrichmentStatus.Completed
                ? new EnrichmentResult.Success(jobId, job.BoatId ?? 0, job.SelectedMatchId)
                : new EnrichmentResult.Cancelled(jobId);
        }

        var context = await BuildInitialContextAsync(job, resumePayload, ct);

        // On resume, advance past SpecResolution (it has already "completed" from the
        // callback's perspective) so we re-enter at PerformanceRatios.
        var startStageValue = (int)(job.CurrentStage ?? EnrichmentStage.SpecResolution);
        if (resumePayload is not null && job.CurrentStage == EnrichmentStage.SpecResolution)
        {
            startStageValue = (int)EnrichmentStage.PerformanceRatios;
        }

        job.Status = EnrichmentStatus.Running;
        if (job.StartedUtc is null) job.StartedUtc = DateTime.UtcNow;
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);

        foreach (var stage in _stages.Where(s => (int)s.Stage >= startStageValue))
        {
            job.CurrentStage = stage.Stage;
            await _store.SaveAsync(job, ct);
            await _broadcaster.BroadcastAsync(job, ct);

            // T-0328 — idempotency: skip stage if a successful run already exists
            // for this (listingKey, stage, contentHash). Prevents double-writes
            // from Hangfire retries / resume races.
            var listingKey = job.BoatListingId ?? job.Id;
            var contentHash = ComputeContentHash(job, context, stage.Stage);
            var token = ComputeIdempotencyToken(listingKey, stage.Stage, contentHash);

            var prior = await _stageRuns.GetByTokenAsync(token, ct);
            if (prior is { Success: true })
            {
                _logger.LogInformation(
                    "job {JobId} stage {Stage} skipped — idempotency token {Token} already succeeded",
                    job.Id, stage.Stage, token);
                _metrics.RecordStage(stage.Stage, "idempotent_skip", 0);
                continue;
            }

            var runRecord = new BoatEnrichmentStageRun
            {
                BoatEnrichmentJobId = job.Id,
                ListingKey = listingKey,
                Stage = stage.Stage,
                ContentHash = contentHash,
                IdempotencyToken = token,
            };

            var sw = Stopwatch.StartNew();
            StageOutcome outcome;
            try
            {
                outcome = await stage.ExecuteAsync(context, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                job.Status = EnrichmentStatus.Cancelled;
                await _store.SaveAsync(job, ct);
                await _broadcaster.BroadcastAsync(job, ct);
                return new EnrichmentResult.Cancelled(jobId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "unhandled exception in stage {Stage} for job {JobId}", stage.Stage, jobId);
                outcome = new StageOutcome.Fail($"unhandled: {ex.Message}", Retryable: true);
            }
            sw.Stop();

            switch (outcome)
            {
                case StageOutcome.Continue c:
                    _metrics.RecordStage(stage.Stage, "continue", sw.Elapsed.TotalMilliseconds);
                    await _stageRuns.RecordSuccessAsync(runRecord, ct);
                    context = c.Next;
                    continue;

                case StageOutcome.Suspend s:
                    _metrics.RecordStage(stage.Stage, "suspend", sw.Elapsed.TotalMilliseconds);
                    // Suspend is not "success" — the stage will re-enter on resume.
                    // Don't persist a success token, but do not record failure either.
                    job.Status = EnrichmentStatus.AwaitingCallback;
                    job.CurrentStage = stage.Stage;
                    await _store.SaveAsync(job, ct);
                    await _broadcaster.BroadcastAsync(job, ct);
                    return new EnrichmentResult.Suspended(jobId, s.Reason);

                case StageOutcome.RequiresModeration mod:
                    _metrics.RecordStage(stage.Stage, "moderation", sw.Elapsed.TotalMilliseconds);
                    job.Status = EnrichmentStatus.AwaitingModeration;
                    job.Moderation = ModerationStatus.Pending;
                    if (!string.IsNullOrWhiteSpace(mod.Reason))
                    {
                        job.ModerationNotes = mod.Reason;
                    }
                    await _store.SaveAsync(job, ct);
                    await _broadcaster.BroadcastAsync(job, ct);
                    return new EnrichmentResult.RequiresModeration(jobId, context.Matches.Count);

                case StageOutcome.Fail f:
                    _metrics.RecordStage(stage.Stage, "fail", sw.Elapsed.TotalMilliseconds);
                    runRecord.FailureReason = f.Reason;
                    await _stageRuns.RecordFailureAsync(runRecord, ct);
                    return await HandleFailureAsync(job, stage.Stage, f, ct);
            }
        }

        job.Status = EnrichmentStatus.Completed;
        job.CompletedUtc = DateTime.UtcNow;
        job.CurrentStage = EnrichmentStage.Persistence;
        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);
        _metrics.RecordJob(job.Scope, EnrichmentStatus.Completed);
        return new EnrichmentResult.Success(jobId, context.WorkingBoat.Id, context.SelectedMatchId);
    }

    private async Task<EnrichmentContext> BuildInitialContextAsync(
        BoatEnrichmentJob job, EnrichmentResultPayload? payload, CancellationToken ct)
    {
        Boat workingBoat;
        if (job.BoatId is { } id)
        {
            workingBoat = await _db.Boats.FirstOrDefaultAsync(b => b.Id == id, ct)
                ?? BoatFromJob(job);
        }
        else
        {
            workingBoat = BoatFromJob(job);
        }

        BoatListing? listing = null;
        if (job.BoatListingId is { } listingId)
        {
            listing = await _db.BoatListings.FirstOrDefaultAsync(l => l.Id == listingId, ct);
        }

        var ctx = new EnrichmentContext
        {
            JobId = job.Id,
            Scope = job.Scope,
            WorkingBoat = workingBoat,
            WorkingListing = listing,
        };

        if (payload is not null)
        {
            ctx = ctx.With(payload.Matches);
            var top = payload.Matches.MaxBy(m => m.Confidence);
            if (top is not null)
            {
                await PersistMatchesAsync(job, payload.Matches, ct);

                // Listing-scope jobs with multiple candidate matches must pause
                // at PersistenceStage for human moderation. Auto-selecting the
                // top match here would suppress that gate. Surface the top
                // match's specs so downstream ratio/description/validation
                // stages have data, but leave SelectedMatchId unset so
                // PersistenceStage's moderation fork fires. Single-match or
                // non-listing jobs auto-select as before.
                var requiresModeration =
                    job.Scope == EnrichmentScope.Listing
                    && payload.Matches.Count > 1
                    && job.Moderation != ModerationStatus.Approved
                    && job.Moderation != ModerationStatus.AutoApproved;

                if (requiresModeration)
                {
                    ctx = ctx with { ResolvedSpecs = top.Specs };
                }
                else
                {
                    ctx = ctx.WithSelectedMatch(top.Id, top.Specs);
                }
            }
        }
        else if (job.Matches.Count > 0 && job.SelectedMatchId is { } selected)
        {
            var m = job.Matches.First(x => x.Id == selected);
            var specs = SpecsFromMatch(m);
            ctx = ctx.WithSelectedMatch(m.Id, specs);
        }

        return ctx;
    }

    private static Boat BoatFromJob(BoatEnrichmentJob job) => new()
    {
        Make = job.Make ?? string.Empty,
        Model = job.Model ?? string.Empty,
        YearIntroduced = job.Year,
    };

    private async Task PersistMatchesAsync(BoatEnrichmentJob job,
        IReadOnlyList<SailboatDataMatchDto> matches, CancellationToken ct)
    {
        foreach (var dto in matches)
        {
            // dto.Id is produced by the Python side and may be a deterministic hash;
            // in our storage the primary key is db-generated.
            var entity = new SailboatDataMatch
            {
                BoatEnrichmentJobId = job.Id,
                BoatName = dto.CanonicalName,
                SailboatDataUrl = dto.SourceUrl,
                SailboatDataSlug = dto.SourceSlug,
                ConfidenceScore = dto.Confidence,
                Rank = dto.Rank,
                Loa = ToDouble(dto.Specs.LengthOverallFt),
                Lwl = ToDouble(dto.Specs.LengthWaterlineFt),
                Beam = ToDouble(dto.Specs.BeamFt),
                Draft = ToDouble(dto.Specs.DraftFt),
                Displacement = ToDouble(dto.Specs.DisplacementLbs),
                Ballast = ToDouble(dto.Specs.BallastLbs),
                SailArea = ToDouble(dto.Specs.SailAreaSqFt),
                HullType = dto.Specs.HullType,
                RigType = dto.Specs.RigType,
                Designer = dto.Specs.Designer,
                Builder = dto.Specs.Builder,
                YearIntroduced = dto.Specs.FirstYearBuilt,
                YearDiscontinued = dto.Specs.LastYearBuilt,
                DomCaptureId = dto.DomCaptureId,
            };
            _db.SailboatDataMatches.Add(entity);
        }
        await _db.SaveChangesAsync(ct);
    }

    private static double? ToDouble(decimal? v) => v.HasValue ? (double)v.Value : null;
    private static decimal? ToDecimal(double? v) => v.HasValue ? (decimal)v.Value : null;

    private static SailboatDataSpecs SpecsFromMatch(SailboatDataMatch m) => new(
        LengthOverallFt: ToDecimal(m.Loa),
        LengthWaterlineFt: ToDecimal(m.Lwl),
        BeamFt: ToDecimal(m.Beam),
        DraftFt: ToDecimal(m.Draft),
        DisplacementLbs: ToDecimal(m.Displacement),
        BallastLbs: ToDecimal(m.Ballast),
        SailAreaSqFt: ToDecimal(m.SailArea),
        HullType: m.HullType,
        RigType: m.RigType,
        Designer: m.Designer,
        Builder: m.Builder,
        FirstYearBuilt: m.YearIntroduced,
        LastYearBuilt: m.YearDiscontinued);

    private async Task<EnrichmentResult> HandleFailureAsync(
        BoatEnrichmentJob job, EnrichmentStage stage, StageOutcome.Fail fail, CancellationToken ct)
    {
        job.AttemptCount += 1;
        job.FailureReason = fail.Reason;
        job.IsRetryable = fail.Retryable;

        if (fail.Retryable && job.AttemptCount < job.MaxAttempts)
        {
            job.Status = EnrichmentStatus.Queued;
            _logger.LogWarning(
                "job {JobId} retry {Attempt}/{Max} after {Stage} failure: {Reason}",
                job.Id, job.AttemptCount, job.MaxAttempts, stage, fail.Reason);
        }
        else
        {
            job.Status = fail.Retryable ? EnrichmentStatus.DeadLettered : EnrichmentStatus.Failed;
            _metrics.RecordJob(job.Scope, job.Status);
            if (job.Status == EnrichmentStatus.DeadLettered) _metrics.RecordDeadLetter();
        }

        await _store.SaveAsync(job, ct);
        await _broadcaster.BroadcastAsync(job, ct);

        if (job.Status == EnrichmentStatus.DeadLettered)
            return new EnrichmentResult.DeadLettered(job.Id, fail.Reason);
        return new EnrichmentResult.Failed(job.Id, stage, fail.Reason, fail.Retryable);
    }

    /// <summary>
    /// SHA1 of <c>$"{listingKey}:{stage}:{contentHash}"</c> — the deterministic
    /// idempotency token for a single (target, stage, inputs) tuple.
    /// </summary>
    private static string ComputeIdempotencyToken(int listingKey, EnrichmentStage stage, string contentHash)
    {
        var raw = $"{listingKey}:{(int)stage}:{contentHash}";
        return Sha1Hex(raw);
    }

    /// <summary>
    /// Stable SHA1 hex of the inputs the stage will use. Order is fixed and
    /// values are normalized so equivalent inputs always produce the same hash.
    /// </summary>
    private static string ComputeContentHash(BoatEnrichmentJob job, EnrichmentContext ctx, EnrichmentStage stage)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.Append("v1|");
        sb.Append("scope=").Append((int)job.Scope).Append('|');
        sb.Append("stage=").Append((int)stage).Append('|');
        sb.Append("boatId=").Append(job.BoatId?.ToString(inv) ?? "-").Append('|');
        sb.Append("listingId=").Append(job.BoatListingId?.ToString(inv) ?? "-").Append('|');
        sb.Append("make=").Append(Norm(job.Make)).Append('|');
        sb.Append("model=").Append(Norm(job.Model)).Append('|');
        sb.Append("year=").Append(job.Year?.ToString(inv) ?? "-").Append('|');
        sb.Append("selectedMatch=").Append(ctx.SelectedMatchId?.ToString(inv) ?? "-").Append('|');

        if (ctx.ResolvedSpecs is { } s)
        {
            sb.Append("specs=")
              .Append(s.LengthOverallFt?.ToString(inv) ?? "-").Append(',')
              .Append(s.LengthWaterlineFt?.ToString(inv) ?? "-").Append(',')
              .Append(s.BeamFt?.ToString(inv) ?? "-").Append(',')
              .Append(s.DraftFt?.ToString(inv) ?? "-").Append(',')
              .Append(s.DisplacementLbs?.ToString(inv) ?? "-").Append(',')
              .Append(s.BallastLbs?.ToString(inv) ?? "-").Append(',')
              .Append(s.SailAreaSqFt?.ToString(inv) ?? "-").Append(',')
              .Append(Norm(s.HullType)).Append(',')
              .Append(Norm(s.RigType)).Append(',')
              .Append(Norm(s.Designer)).Append(',')
              .Append(Norm(s.Builder)).Append(',')
              .Append(s.FirstYearBuilt?.ToString(inv) ?? "-").Append(',')
              .Append(s.LastYearBuilt?.ToString(inv) ?? "-")
              .Append('|');
        }
        else
        {
            sb.Append("specs=-|");
        }

        if (!string.IsNullOrEmpty(ctx.GeneratedDescription))
        {
            sb.Append("desc=").Append(Sha1Hex(ctx.GeneratedDescription)).Append('|');
        }

        return Sha1Hex(sb.ToString());

        static string Norm(string? v) => string.IsNullOrWhiteSpace(v) ? "-" : v.Trim().ToLowerInvariant();
    }

    private static string Sha1Hex(string input)
    {
        var bytes = SHA1.HashData(Encoding.UTF8.GetBytes(input));
        var hex = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes) hex.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        return hex.ToString();
    }
}
