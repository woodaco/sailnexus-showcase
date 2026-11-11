using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.Semantic.Sub;

public sealed class ClusterMaintenanceService : IClusterMaintenanceService
{
    // Anything older than 24h is considered stale and gets re-embedded by
    // a reconcile sweep. Matches the staleness threshold used in
    // ClusterAdminService.ComputeEmbeddingCoverageAsync so the Health
    // page's "Stale (>1d)" count and the reconcile target align.
    private static readonly TimeSpan StalenessThreshold = TimeSpan.FromHours(24);

    private readonly SailboatNexusContext _context;
    private readonly IBoatIndexingService _indexing;
    private readonly ILogger<ClusterMaintenanceService> _logger;

    public ClusterMaintenanceService(
        SailboatNexusContext context,
        IBoatIndexingService indexing,
        ILogger<ClusterMaintenanceService> logger)
    {
        _context = context;
        _indexing = indexing;
        _logger = logger;
    }

    public async Task<ClusterMaintenanceRun> ReconcileAsync(
        string triggeredByUserId,
        string? notes = null,
        CancellationToken ct = default)
    {
        var run = new ClusterMaintenanceRun
        {
            Kind = ClusterMaintenanceRunKind.Reconcile,
            Scope = null,
            StartedAt = DateTime.UtcNow,
            Status = ClusterMaintenanceRunStatus.Running,
            TriggeredByUserId = string.IsNullOrWhiteSpace(triggeredByUserId) ? "system" : triggeredByUserId,
            Notes = Truncate(notes, 2000),
        };
        await _context.Set<ClusterMaintenanceRun>().AddAsync(run, ct);
        await _context.SaveChangesAsync(ct);

        try
        {
            var stalenessCutoff = DateTime.UtcNow - StalenessThreshold;
            var candidates = await _context.BoatListings
                .AsNoTracking()
                .Where(b => b.IsActive && !b.IsDeleted
                    && (b.LastIndexedAt == null || b.LastIndexedAt < stalenessCutoff))
                .Select(b => b.Id)
                .ToListAsync(ct);

            run.ItemsConsidered = candidates.Count;
            if (candidates.Count > 0)
            {
                await _indexing.EnqueueBatchIndexAsync(candidates);
                run.ItemsAffected = candidates.Count;
            }
            run.Status = ClusterMaintenanceRunStatus.Succeeded;
            run.FinishedAt = DateTime.UtcNow;
            _logger.LogInformation(
                "ClusterMaintenance reconcile run {RunId} enqueued {Count} stale/never-indexed boats",
                run.Id, run.ItemsAffected);
        }
        catch (Exception ex)
        {
            run.Status = ClusterMaintenanceRunStatus.Failed;
            run.FinishedAt = DateTime.UtcNow;
            run.ErrorMessage = Truncate(ex.Message, 1000);
            _logger.LogError(ex, "ClusterMaintenance reconcile run {RunId} failed", run.Id);
        }
        finally
        {
            await _context.SaveChangesAsync(ct);
        }
        return run;
    }

    public async Task<ClusterMaintenanceRun> ReindexAsync(
        string scope,
        string triggeredByUserId,
        string? notes = null,
        CancellationToken ct = default)
    {
        var normalizedScope = (scope ?? "stale").Trim().ToLowerInvariant() switch
        {
            "all" => "all",
            _ => "stale",
        };

        var run = new ClusterMaintenanceRun
        {
            Kind = ClusterMaintenanceRunKind.Reindex,
            Scope = normalizedScope,
            StartedAt = DateTime.UtcNow,
            Status = ClusterMaintenanceRunStatus.Running,
            TriggeredByUserId = string.IsNullOrWhiteSpace(triggeredByUserId) ? "system" : triggeredByUserId,
            Notes = Truncate(notes, 2000),
        };
        await _context.Set<ClusterMaintenanceRun>().AddAsync(run, ct);
        await _context.SaveChangesAsync(ct);

        try
        {
            var query = _context.BoatListings
                .AsNoTracking()
                .Where(b => b.IsActive && !b.IsDeleted);
            if (normalizedScope == "stale")
            {
                var cutoff = DateTime.UtcNow - StalenessThreshold;
                query = query.Where(b => b.LastIndexedAt == null || b.LastIndexedAt < cutoff);
            }

            var candidates = await query.Select(b => b.Id).ToListAsync(ct);
            run.ItemsConsidered = candidates.Count;
            if (candidates.Count > 0)
            {
                await _indexing.EnqueueBatchIndexAsync(candidates);
                run.ItemsAffected = candidates.Count;
            }
            run.Status = ClusterMaintenanceRunStatus.Succeeded;
            run.FinishedAt = DateTime.UtcNow;
            _logger.LogInformation(
                "ClusterMaintenance reindex run {RunId} scope={Scope} enqueued {Count} boats",
                run.Id, normalizedScope, run.ItemsAffected);
        }
        catch (Exception ex)
        {
            run.Status = ClusterMaintenanceRunStatus.Failed;
            run.FinishedAt = DateTime.UtcNow;
            run.ErrorMessage = Truncate(ex.Message, 1000);
            _logger.LogError(ex, "ClusterMaintenance reindex run {RunId} failed", run.Id);
        }
        finally
        {
            await _context.SaveChangesAsync(ct);
        }
        return run;
    }

    public async Task<IReadOnlyList<ClusterMaintenanceRun>> ListRunsAsync(
        int limit = 25,
        CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, 200);
        return await _context.Set<ClusterMaintenanceRun>()
            .AsNoTracking()
            .OrderByDescending(r => r.StartedAt)
            .Take(limit)
            .ToListAsync(ct);
    }

    public async Task<DateTime?> GetLastReconcileAtAsync(CancellationToken ct = default)
    {
        return await _context.Set<ClusterMaintenanceRun>()
            .AsNoTracking()
            .Where(r => r.Kind == ClusterMaintenanceRunKind.Reconcile
                && r.Status == ClusterMaintenanceRunStatus.Succeeded)
            .OrderByDescending(r => r.FinishedAt)
            .Select(r => (DateTime?)r.FinishedAt)
            .FirstOrDefaultAsync(ct);
    }

    private static string? Truncate(string? value, int max)
    {
        if (value is null) return null;
        return value.Length <= max ? value : value[..max];
    }
}
