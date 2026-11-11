using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.Catalog;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using SailNexus.Utilities;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class ListingRepository
{

    public override async Task<BoatListing> AddAsync(BoatListing listing, CancellationToken cancellationToken = default)
    {
        listing.FirstSeenDate = DateTime.UtcNow;
        listing.LastSeenDate = DateTime.UtcNow;
        listing.LastUpdatedDate = DateTime.UtcNow;
        listing.IsActive = true;
        listing.IsDeleted = false;

        // CRITICAL: Ensure navigation property is not set to prevent EF Core from trying to insert
        // a tracked/existing Boat entity. Only the BoatId FK should be set.
        if (listing.Boat != null)
        {
            _logger.LogWarning("Listing has Boat navigation property set - clearing to prevent EF tracking issues. BoatId: {BoatId}", listing.BoatId);
            // Preserve the BoatId FK before clearing navigation
            var boatId = listing.BoatId ?? listing.Boat.Id;

            // CRITICAL: Detach the boat from context if it's being tracked
            // This prevents EF Core from trying to insert/update the Boat entity
            var boatEntry = _context.Entry(listing.Boat);
            if (boatEntry.State != EntityState.Detached)
            {
                _logger.LogDebug("Detaching Boat entity {BoatId} from context (state was: {State})",
                    listing.Boat.Id, boatEntry.State);
                boatEntry.State = EntityState.Detached;
            }

            listing.Boat = null;
            listing.BoatId = boatId;
        }

        var result = await base.AddAsync(listing, cancellationToken);
        _logger.LogInformation("Created new listing {ListingId} - {Title}", result.Id, result.Title);
        return result;
    }

    /// <summary>
    /// Track a listing without saving immediately (for transaction use).
    /// Includes the same safety checks as AddAsync for Boat navigation property.
    /// </summary>
    public override async Task<BoatListing> TrackAsync(BoatListing listing)
    {
        // FirstSeenDate is a non-nullable DateTime, so check for default value
        if (listing.FirstSeenDate == default)
            listing.FirstSeenDate = DateTime.UtcNow;
        listing.LastSeenDate = DateTime.UtcNow;
        listing.LastUpdatedDate = DateTime.UtcNow;
        listing.IsActive = true;
        listing.IsDeleted = false;

        // CRITICAL: Same safety check as AddAsync - prevent EF tracking conflicts
        if (listing.Boat != null)
        {
            _logger.LogWarning("TrackAsync: Listing has Boat navigation property set - clearing to prevent EF tracking issues. BoatId: {BoatId}", listing.BoatId);
            var boatId = listing.BoatId ?? listing.Boat.Id;

            // Detach the boat from context if it's being tracked
            var boatEntry = _context.Entry(listing.Boat);
            if (boatEntry.State != EntityState.Detached)
            {
                _logger.LogDebug("TrackAsync: Detaching Boat entity {BoatId} from context (state was: {State})",
                    listing.Boat.Id, boatEntry.State);
                boatEntry.State = EntityState.Detached;
            }

            listing.Boat = null;
            listing.BoatId = boatId;
        }

        var result = await base.TrackAsync(listing);
        _logger.LogDebug("Tracked listing for later save: {Title} (BoatId: {BoatId})", listing.Title, listing.BoatId);
        return result;
    }

    public override async Task<BoatListing> UpdateAsync(BoatListing listing, CancellationToken cancellationToken = default)
    {
        // Check if analysis-affecting fields changed - invalidate cached analysis if so.
        // Also snapshot IsActive/IsDeleted to detect a ListingReturned transition
        // for the V2 alert pipeline (previously inactive → now active).
        var existingData = await _dbSet.AsNoTracking()
            .Where(b => b.Id == listing.Id)
            .Select(b => new { b.Price, b.Condition, b.EngineHours, b.Year, b.Description, b.IsActive, b.IsDeleted })
            .FirstOrDefaultAsync(cancellationToken);

        var previouslyInactive = existingData != null
            && (!existingData.IsActive || existingData.IsDeleted);
        var nowActive = listing.IsActive && !listing.IsDeleted;
        var isReturning = previouslyInactive && nowActive;

        if (existingData != null)
        {
            var needsInvalidation =
                existingData.Price != listing.Price ||
                existingData.Condition != listing.Condition ||
                existingData.EngineHours != listing.EngineHours ||
                existingData.Year != listing.Year ||
                existingData.Description != listing.Description;

            if (needsInvalidation)
            {
                listing.AnalysisStatus = nameof(SailNexus.DTOs.Boats.Analysis.AnalysisStatus.NeverAnalyzed);
                listing.AnalysisBatchId = null;
                _logger.LogInformation("Invalidated AI analysis for listing {ListingId} due to data change", listing.Id);
            }
        }

        listing.LastSeenDate = DateTime.UtcNow;
        listing.LastUpdatedDate = DateTime.UtcNow;

        // V2 alert pipeline: if this update reactivates a previously-inactive
        // listing, emit ListingReturned. Staged into the context so it commits
        // atomically with the SaveChangesAsync below.
        if (isReturning)
        {
            _domainEvents.Stage(
                CatalogEventType.ListingReturned,
                boatListingId: listing.Id,
                payloadJson: JsonSerializer.Serialize(new
                {
                    source = listing.Source,
                    wasDeleted = existingData!.IsDeleted,
                    wasInactive = !existingData.IsActive
                }));
        }

        // Check if entity is already being tracked to prevent tracking conflicts
        var existingEntry = _context.Entry(listing);
        if (existingEntry.State == EntityState.Detached)
        {
            _dbSet.Update(listing);
        }
        else
        {
            // Entity is already tracked, just mark it as modified
            existingEntry.State = EntityState.Modified;
        }

        await SaveChangesAsync();

        if (isReturning) _outboxNotifier.KickDrain();

        _logger.LogDebug("Updated listing {ListingId} - {Title}", listing.Id, listing.Title);
        return listing;
    }

    public async Task SoftDeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var listing = await _dbSet.FindAsync(id, cancellationToken);
        if (listing != null)
        {
            var wasActive = listing.IsActive && !listing.IsDeleted;

            listing.IsDeleted = true;
            listing.IsActive = false;
            listing.LastUpdatedDate = DateTime.UtcNow;

            // V2 alert pipeline: emit ListingRemoved only when the listing
            // was actually live. Deleting an already-inactive listing is a
            // cleanup, not a user-visible event.
            if (wasActive)
            {
                _domainEvents.Stage(
                    CatalogEventType.ListingRemoved,
                    boatListingId: id,
                    payloadJson: JsonSerializer.Serialize(new
                    {
                        reason = "soft_delete",
                        source = listing.Source
                    }));
            }

            await SaveChangesAsync();
            if (wasActive) _outboxNotifier.KickDrain();
            _logger.LogInformation("Soft deleted listing {ListingId}", id);

            if (wasActive)
            {
                await EnqueueFixtureInvalidationsAsync(new[] { id }, "soft_delete");
            }
        }
    }

}
