using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Admin;
using SailNexus.Infrastructure;
using SailNexus.Utilities;

namespace SailNexus.Jobs;

/// <summary>
/// W10-11: Background normalization sweep. Replaces the previous synchronous
/// in-request controller path, which blocked the admin request for minutes on
/// large boat tables. Progress is published to Redis via <see cref="ICacheService"/>
/// under <c>boat-norm:run:{runId}</c>; the controller polls that key for
/// status updates.
/// </summary>
public class BoatNormalizationJob
{
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cache;
    private readonly ILogger<BoatNormalizationJob> _logger;

    private const int BatchSize = 500;
    private static readonly TimeSpan ProgressTtl = TimeSpan.FromHours(2);

    public BoatNormalizationJob(
        SailboatNexusContext context,
        ICacheService cache,
        ILogger<BoatNormalizationJob> logger)
    {
        _context = context;
        _cache = cache;
        _logger = logger;
    }

    internal static string ProgressKey(string runId) => $"boat-norm:run:{runId}";

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    [AutomaticRetry(Attempts = 0)]
    [Queue("default")]
    public async Task RunAsync(string runId, bool dryRun, CancellationToken ct = default)
    {
        var key = ProgressKey(runId);
        var progress = new BoatNormalizationRunProgressDto
        {
            RunId = runId,
            DryRun = dryRun,
            Status = BoatNormalizationRunStatus.Running,
            StartedAt = DateTime.UtcNow,
        };
        await _cache.SetAsync(key, progress, ProgressTtl, ct);

        try
        {
            _logger.LogInformation(
                "Boat normalization run {RunId} starting (dryRun={DryRun})",
                runId, dryRun);

            await ProcessListingsAsync(progress, key, dryRun, ct);
            await ProcessBoatsAsync(progress, key, dryRun, ct);

            progress.Status = BoatNormalizationRunStatus.Completed;
            progress.CompletedAt = DateTime.UtcNow;
            await _cache.SetAsync(key, progress, ProgressTtl, ct);

            _logger.LogInformation(
                "Boat normalization run {RunId} complete: {ListingsUpdated}/{ListingsScanned} listings, {BoatsUpdated}/{BoatsScanned} boats",
                runId, progress.ListingsUpdated, progress.ListingsScanned,
                progress.BoatsUpdated, progress.BoatsScanned);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Boat normalization run {RunId} failed", runId);
            progress.Status = BoatNormalizationRunStatus.Failed;
            progress.CompletedAt = DateTime.UtcNow;
            progress.ErrorMessage = ex.Message;
            await _cache.SetAsync(key, progress, ProgressTtl, CancellationToken.None);
            throw;
        }
    }

    private async Task ProcessListingsAsync(
        BoatNormalizationRunProgressDto progress,
        string key,
        bool dryRun,
        CancellationToken ct)
    {
        var lastId = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var batch = await _context.BoatListings
                .Where(b => b.Id > lastId && (b.Make != null || b.Model != null))
                .OrderBy(b => b.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0) break;

            foreach (var listing in batch)
            {
                var newMake = string.IsNullOrWhiteSpace(listing.Make)
                    ? listing.Make
                    : BoatDataNormalizer.NormalizeMake(listing.Make);
                var newModel = string.IsNullOrWhiteSpace(listing.Model)
                    ? listing.Model
                    : BoatDataNormalizer.NormalizeModel(listing.Model);

                if (newMake != listing.Make || newModel != listing.Model)
                {
                    progress.ListingsUpdated++;
                    if (!dryRun)
                    {
                        listing.Make = newMake;
                        listing.Model = newModel;
                    }
                }
            }

            progress.ListingsScanned += batch.Count;
            lastId = batch[^1].Id;

            if (!dryRun)
            {
                await _context.SaveChangesAsync(ct);
            }
            else
            {
                // Drop tracked entities so the next batch doesn't accumulate.
                foreach (var l in batch)
                {
                    _context.Entry(l).State = EntityState.Detached;
                }
            }

            await _cache.SetAsync(key, progress, ProgressTtl, ct);
        }
    }

    private async Task ProcessBoatsAsync(
        BoatNormalizationRunProgressDto progress,
        string key,
        bool dryRun,
        CancellationToken ct)
    {
        var lastId = 0;
        while (true)
        {
            ct.ThrowIfCancellationRequested();

            var batch = await _context.Boats
                .Where(b => b.Id > lastId && (b.Make != null || b.Model != null))
                .OrderBy(b => b.Id)
                .Take(BatchSize)
                .ToListAsync(ct);

            if (batch.Count == 0) break;

            foreach (var boat in batch)
            {
                var newMake = string.IsNullOrWhiteSpace(boat.Make)
                    ? boat.Make
                    : BoatDataNormalizer.NormalizeMake(boat.Make);
                var newModel = string.IsNullOrWhiteSpace(boat.Model)
                    ? boat.Model
                    : BoatDataNormalizer.NormalizeModel(boat.Model);

                if (newMake != boat.Make || newModel != boat.Model)
                {
                    progress.BoatsUpdated++;
                    if (!dryRun)
                    {
                        boat.Make = newMake!;
                        boat.Model = newModel!;
                    }
                }
            }

            progress.BoatsScanned += batch.Count;
            lastId = batch[^1].Id;

            if (!dryRun)
            {
                await _context.SaveChangesAsync(ct);
            }
            else
            {
                foreach (var b in batch)
                {
                    _context.Entry(b).State = EntityState.Detached;
                }
            }

            await _cache.SetAsync(key, progress, ProgressTtl, ct);
        }
    }
}
