#nullable enable
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SailNexus.Data;
using SailNexus.Models.Enrichment;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// Atomically applies the enriched state. For listing-scope jobs with multiple
/// matches and no user-selected match yet, returns RequiresModeration.
/// </summary>
public sealed class PersistenceStage : IEnrichmentStage
{
    private readonly SailboatNexusContext _db;
    private readonly ILogger<PersistenceStage> _logger;

    public PersistenceStage(SailboatNexusContext db, ILogger<PersistenceStage> logger)
    {
        _db = db;
        _logger = logger;
    }

    public EnrichmentStage Stage => EnrichmentStage.Persistence;

    public async Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
    {
        var job = await _db.BoatEnrichmentJobs
            .Include(j => j.Matches)
            .Include(j => j.Boat)
            .Include(j => j.BoatListing)
            .FirstOrDefaultAsync(j => j.Id == ctx.JobId, ct);

        if (job is null)
        {
            return new StageOutcome.Fail($"job {ctx.JobId} not found for persistence", Retryable: false);
        }

        // Moderation fork: listing jobs with >1 match and no selection require human review.
        if (ctx.Scope == EnrichmentScope.Listing
            && ctx.Matches.Count > 1
            && ctx.SelectedMatchId is null
            && job.Moderation != ModerationStatus.Approved
            && job.Moderation != ModerationStatus.AutoApproved)
        {
            return new StageOutcome.RequiresModeration(ctx.Matches.Select(m => m.Id).ToList());
        }

        // The InMemory provider used by integration tests does not support
        // transactions. Skip the transaction wrapper when the active provider
        // can't honor it; production providers (SQL Server) take the real path.
        IDbContextTransaction? tx = _db.Database.IsRelational()
            ? await _db.Database.BeginTransactionAsync(ct)
            : null;
        try
        {
            // Persist the working boat. For both SingleBoat and Listing scopes
            // we need the canonical Boat row to exist so the listing FK can
            // point at it. If the working boat is brand-new (Id == 0), Add it;
            // otherwise Update.
            if (ctx.WorkingBoat.Id == 0)
            {
                _db.Boats.Add(ctx.WorkingBoat);
                // Flush so we get the generated PK before linking the listing.
                await _db.SaveChangesAsync(ct);
            }
            else
            {
                _db.Boats.Update(ctx.WorkingBoat);
            }
            ctx.WorkingBoat.LastEnriched = DateTime.UtcNow;
            ctx.WorkingBoat.LastEnrichedDate = DateTime.UtcNow;
            ctx.WorkingBoat.EnrichmentSource = "sailboatdata.com";

            if (ctx.Scope == EnrichmentScope.Listing && job.BoatListingId is { } listingId)
            {
                var listing = await _db.BoatListings.FirstOrDefaultAsync(l => l.Id == listingId, ct);
                if (listing is not null && ctx.WorkingBoat.Id != 0)
                {
                    listing.BoatId = ctx.WorkingBoat.Id;
                    ReconcileListingFromCanonicalBoat(listing, ctx.WorkingBoat);
                    _db.BoatListings.Update(listing);
                }
            }

            job.SelectedMatchId = ctx.SelectedMatchId;
            job.Status = EnrichmentStatus.Completed;
            job.CompletedUtc = DateTime.UtcNow;
            job.CurrentStage = EnrichmentStage.Persistence;
            _db.BoatEnrichmentJobs.Update(job);

            await _db.SaveChangesAsync(ct);
            if (tx is not null) await tx.CommitAsync(ct);

            return new StageOutcome.Continue(ctx);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            _logger.LogWarning(ex, "persistence concurrency conflict for job {JobId}", ctx.JobId);
            if (tx is not null) await tx.RollbackAsync(ct);
            return new StageOutcome.Fail("concurrency conflict on persistence", Retryable: true);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "persistence failure for job {JobId}", ctx.JobId);
            if (tx is not null) await tx.RollbackAsync(ct);
            return new StageOutcome.Fail($"persistence error: {ex.Message}", Retryable: true);
        }
        finally
        {
            if (tx is not null) await tx.DisposeAsync();
        }
    }

    /// <summary>
    /// After enrichment resolves a canonical <see cref="Models.Listings.Boat"/>
    /// match, push the canonical Year / Make / Model / LengthOverall /
    /// HullMaterial back onto the listing row (W6-9). The scraped values are
    /// often abbreviated ("Catalina" vs "Catalina Yachts"), typo'd, or
    /// missing entirely; the enrichment match represents human-curated
    /// sailboatdata.com data, so it wins. We only overwrite when the
    /// canonical value is non-null/non-empty — preserving listing-specific
    /// data the model registry doesn't have (e.g. a listing's specific year
    /// when YearIntroduced is null on the model).
    /// </summary>
    private static void ReconcileListingFromCanonicalBoat(
        Models.Listings.BoatListing listing,
        Models.Listings.Boat canonical)
    {
        if (!string.IsNullOrWhiteSpace(canonical.Make))
        {
            listing.Make = canonical.Make;
        }
        if (!string.IsNullOrWhiteSpace(canonical.Model))
        {
            listing.Model = canonical.Model;
        }
        // YearIntroduced is the model's "introduced" year — never the listing's
        // build year. Only fall back to it when the listing has no scraped
        // year of its own.
        if (!listing.Year.HasValue && canonical.YearIntroduced.HasValue)
        {
            listing.Year = canonical.YearIntroduced;
        }
        if (canonical.LengthOverall.HasValue)
        {
            listing.LengthOverall = canonical.LengthOverall;
        }
        if (!string.IsNullOrWhiteSpace(canonical.HullMaterial))
        {
            listing.HullMaterial = canonical.HullMaterial;
        }
    }
}
