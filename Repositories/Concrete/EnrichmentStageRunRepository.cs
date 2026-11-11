#nullable enable
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Enrichment;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Persistence layer for <see cref="BoatEnrichmentStageRun"/> idempotency tokens.
/// Backed by <see cref="SailboatNexusContext.BoatEnrichmentStageRuns"/>.
/// </summary>
public interface IEnrichmentStageRunRepository
{
    /// <summary>
    /// Returns the prior stage run for the given idempotency token, or null if
    /// the stage has never been executed for those inputs.
    /// </summary>
    Task<BoatEnrichmentStageRun?> GetByTokenAsync(string token, CancellationToken ct);

    /// <summary>
    /// Records a successful stage execution. Idempotent: if a row already exists
    /// for the token, this is a no-op.
    /// </summary>
    Task RecordSuccessAsync(BoatEnrichmentStageRun run, CancellationToken ct);

    /// <summary>
    /// Records a failed stage execution. Idempotent on token; failure rows do
    /// not block re-execution (the pipeline only skips on success=true).
    /// </summary>
    Task RecordFailureAsync(BoatEnrichmentStageRun run, CancellationToken ct);
}

public sealed class EnrichmentStageRunRepository : IEnrichmentStageRunRepository
{
    private readonly SailboatNexusContext _db;

    public EnrichmentStageRunRepository(SailboatNexusContext db)
    {
        _db = db;
    }

    public Task<BoatEnrichmentStageRun?> GetByTokenAsync(string token, CancellationToken ct) =>
        _db.BoatEnrichmentStageRuns
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.IdempotencyToken == token, ct);

    public async Task RecordSuccessAsync(BoatEnrichmentStageRun run, CancellationToken ct)
    {
        run.Success = true;
        run.CompletedUtc = DateTime.UtcNow;
        await UpsertAsync(run, ct);
    }

    public async Task RecordFailureAsync(BoatEnrichmentStageRun run, CancellationToken ct)
    {
        run.Success = false;
        run.CompletedUtc = DateTime.UtcNow;
        await UpsertAsync(run, ct);
    }

    private async Task UpsertAsync(BoatEnrichmentStageRun run, CancellationToken ct)
    {
        var existing = await _db.BoatEnrichmentStageRuns
            .FirstOrDefaultAsync(r => r.IdempotencyToken == run.IdempotencyToken, ct);

        if (existing is null)
        {
            _db.BoatEnrichmentStageRuns.Add(run);
        }
        else
        {
            // Promote failure → success if a retry succeeded; never demote success.
            if (run.Success || !existing.Success)
            {
                existing.Success = run.Success;
                existing.FailureReason = run.FailureReason;
                existing.CompletedUtc = run.CompletedUtc;
            }
        }

        await _db.SaveChangesAsync(ct);
    }
}
