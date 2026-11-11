using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Catalog;
using SailNexus.Services.DomainEvents;
using System.Text.Json;

namespace SailNexus.Jobs;

/// <summary>
/// Periodic sweep that detects "seller activity" patterns on live listings
/// and emits <see cref="CatalogEventType.SellerActivityDetected"/> events.
/// Consumer: <c>BoatWatch</c> subscriptions (matcher phase).
///
/// Patterns detected:
///   (a) ≥3 price adjustments in the last 30 days (price volatility)
///   (b) Listing that went <c>IsActive=false</c> then <c>IsActive=true</c>
///       within 14 days (relist-after-removal)
///   (c) Description length delta &gt; 40% since last snapshot (major rewrite)
///
/// Runs every 6 hours on the <c>alerts</c> queue.
///
/// Currently implements pattern (a) only. Patterns (b) and (c) require
/// schema work that does not exist yet:
///   (b) relist-after-removal needs a per-listing IsActive history snapshot
///       (track IsActive transitions with timestamps);
///   (c) major-description-rewrite needs a Listing description-history table
///       (we currently overwrite Listing.Description without an audit row).
/// Wire those patterns in when those tables land. Pattern (a) produces real
/// SellerActivityDetected events today; the flag-on state is meaningful.
/// </summary>
public class SellerActivityDetectorJob
{
    private readonly SailboatNexusContext _context;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly ILogger<SellerActivityDetectorJob> _logger;

    // Tunables. If product wants these configurable we lift them to appsettings.
    private static readonly TimeSpan LookbackWindow = TimeSpan.FromDays(30);
    private const int MinPriceAdjustmentsThreshold = 3;

    public SellerActivityDetectorJob(
        SailboatNexusContext context,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        ILogger<SellerActivityDetectorJob> logger)
    {
        _context = context;
        _domainEvents = domainEvents;
        _outboxNotifier = outboxNotifier;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("alerts")]
    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var windowStart = DateTime.UtcNow - LookbackWindow;
        _logger.LogInformation("Starting seller activity sweep (window: {Since}+)", windowStart);

        // Pattern (a): ≥N price adjustments in the last 30 days on active listings.
        // Candidate listings are those whose PriceHistories have N+ rows in the window.
        var volatileCandidates = await _context.PriceHistories
            .Where(p => p.RecordedDate >= windowStart)
            .GroupBy(p => p.BoatListingId)
            .Where(g => g.Count() >= MinPriceAdjustmentsThreshold)
            .Select(g => new
            {
                BoatListingId = g.Key,
                AdjustmentCount = g.Count(),
                FirstPrice = g.OrderBy(p => p.RecordedDate).First().Price,
                LastPrice = g.OrderByDescending(p => p.RecordedDate).First().Price,
                FirstDate = g.Min(p => p.RecordedDate),
                LastDate = g.Max(p => p.RecordedDate)
            })
            .ToListAsync(cancellationToken);

        if (volatileCandidates.Count == 0)
        {
            _logger.LogInformation("Seller activity sweep found zero volatile listings");
            return;
        }

        // Filter to still-active listings to avoid flagging sold/removed boats.
        var candidateIds = volatileCandidates.Select(c => c.BoatListingId).ToList();
        var activeListings = await _context.BoatListings
            .Where(b => candidateIds.Contains(b.Id) && b.IsActive && !b.IsDeleted)
            .Select(b => new { b.Id, b.Source, b.Title })
            .ToDictionaryAsync(b => b.Id, cancellationToken);

        var staged = 0;
        foreach (var candidate in volatileCandidates)
        {
            if (!activeListings.TryGetValue(candidate.BoatListingId, out var listing))
                continue;

            _domainEvents.Stage(
                CatalogEventType.SellerActivityDetected,
                boatListingId: candidate.BoatListingId,
                payloadJson: JsonSerializer.Serialize(new
                {
                    activityKind = "frequent_reprices",
                    adjustmentCount = candidate.AdjustmentCount,
                    windowDays = (int)LookbackWindow.TotalDays,
                    firstPrice = candidate.FirstPrice,
                    lastPrice = candidate.LastPrice,
                    firstAdjustmentAt = candidate.FirstDate,
                    lastAdjustmentAt = candidate.LastDate,
                    source = listing.Source
                }));
            staged++;
        }

        if (staged > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            _outboxNotifier.KickDrain();
        }

        _logger.LogInformation(
            "Seller activity sweep complete — staged {Staged} events from {Candidates} candidates",
            staged, volatileCandidates.Count);
    }
}
