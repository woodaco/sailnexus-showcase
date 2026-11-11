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

/// <summary>
/// Repository for managing sailboat listings
/// </summary>
public partial class ListingRepository : GenericRepository<BoatListing>, IListingRepository
{
    private readonly ILogger<ListingRepository> _logger;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly IPromotedFixtureRepository _promotedFixtureRepo;
    private readonly IBackgroundJobClient _backgroundJobClient;

    public ListingRepository(
        SailboatNexusContext context,
        ILogger<ListingRepository> logger,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        IPromotedFixtureRepository promotedFixtureRepo,
        IBackgroundJobClient backgroundJobClient) : base(context)
    {
        _logger = logger;
        _domainEvents = domainEvents;
        _outboxNotifier = outboxNotifier;
        _promotedFixtureRepo = promotedFixtureRepo;
        _backgroundJobClient = backgroundJobClient;
    }

    /// <summary>
    /// Enqueue invalidation jobs for any promoted fixtures tied to the given
    /// listing ids. Called after a save that marked listings inactive so the
    /// on-disk fixtures are archived alongside the catalog event emission.
    /// Best-effort — failures log but never block the caller.
    /// </summary>
    private async Task EnqueueFixtureInvalidationsAsync(IEnumerable<int> listingIds, string reason)
    {
        try
        {
            var ids = listingIds as int[] ?? listingIds.ToArray();
            if (ids.Length == 0) return;

            var promoted = await _promotedFixtureRepo.GetActiveByListingIdsAsync(ids);
            foreach (var row in promoted)
            {
                _backgroundJobClient.Enqueue<FixtureInvalidationJob>(
                    job => job.RunAsync(row.Id, reason));
                _logger.LogInformation(
                    "Enqueued FixtureInvalidationJob for promoted fixture {Id} (listing {ListingId}, reason={Reason})",
                    row.Id, row.BoatListingId, reason);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex,
                "Failed to enqueue fixture invalidations for reason={Reason} — will retry on next listing mutation",
                reason);
        }
    }

}
