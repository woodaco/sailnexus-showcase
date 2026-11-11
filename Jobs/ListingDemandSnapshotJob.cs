using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;

namespace SailNexus.Jobs;

/// <summary>
/// Hourly demand snapshot. Rebuilds per-listing engagement counters
/// (<see cref="ListingMetrics.WeeklyViews"/>, <see cref="ListingMetrics.MonthlyViews"/>,
/// <see cref="ListingMetrics.EngagementScore"/>, <see cref="ListingMetrics.ConversionScore"/>)
/// from raw view/favorite/inquiry tables so the request-time demand
/// rollup in <see cref="Services.Market.MarketStatisticsCalculator"/>
/// reads pre-aggregated numbers instead of running five live counts
/// per market-context call.
///
/// Runs every hour on the <c>analytics</c> queue.
/// </summary>
public class ListingDemandSnapshotJob
{
    private readonly SailboatNexusContext _context;
    private readonly IDemandScoringPolicy _scoring;
    private readonly ILogger<ListingDemandSnapshotJob> _logger;

    public ListingDemandSnapshotJob(
        SailboatNexusContext context,
        IDemandScoringPolicy scoring,
        ILogger<ListingDemandSnapshotJob> logger)
    {
        _context = context;
        _scoring = scoring;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("analytics")]
    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var week = now.AddDays(-7);
        var month = now.AddDays(-30);

        var activeListingIds = await _context.BoatListings
            .AsNoTracking()
            .Where(bl => bl.IsActive)
            .Select(bl => bl.Id)
            .ToListAsync(cancellationToken);

        if (activeListingIds.Count == 0) return;

        // Pull raw engagement counts in four queries — one per table — so
        // the DB does the heavy lifting.
        var weeklyViews = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => activeListingIds.Contains(v.BoatListingId) && v.ViewedAt >= week)
            .GroupBy(v => v.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        var monthlyViews = await _context.UserBoatViews
            .AsNoTracking()
            .Where(v => activeListingIds.Contains(v.BoatListingId) && v.ViewedAt >= month)
            .GroupBy(v => v.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count(), LastViewed = g.Max(x => x.ViewedAt) })
            .ToDictionaryAsync(x => x.Id, x => (x.Count, x.LastViewed), cancellationToken);

        var monthlyFavorites = await _context.UserFavorites
            .AsNoTracking()
            .Where(f => activeListingIds.Contains(f.BoatListingId) && f.CreatedDate >= month)
            .GroupBy(f => f.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        var monthlyInquiries = await _context.BrokerInquiries
            .AsNoTracking()
            .Where(i => activeListingIds.Contains(i.BoatListingId) && i.SentDate >= month)
            .GroupBy(i => i.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        var monthlyShowings = await _context.ShowingRequests
            .AsNoTracking()
            .Where(s => activeListingIds.Contains(s.BoatListingId) && s.RequestDate >= month)
            .GroupBy(s => s.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        var monthlyFinancing = await _context.FinancingInquiries
            .AsNoTracking()
            .Where(f => activeListingIds.Contains(f.BoatListingId) && f.RequestDate >= month)
            .GroupBy(f => f.BoatListingId)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Id, x => x.Count, cancellationToken);

        var existing = await _context.ListingMetrics
            .Where(m => activeListingIds.Contains(m.BoatListingId))
            .ToDictionaryAsync(m => m.BoatListingId, cancellationToken);

        var updated = 0;
        var created = 0;

        foreach (var listingId in activeListingIds)
        {
            var weekly = weeklyViews.GetValueOrDefault(listingId);
            var monthly = monthlyViews.GetValueOrDefault(listingId);
            var favorites = monthlyFavorites.GetValueOrDefault(listingId);
            var inquiries = monthlyInquiries.GetValueOrDefault(listingId);
            var showings = monthlyShowings.GetValueOrDefault(listingId);
            var financing = monthlyFinancing.GetValueOrDefault(listingId);

            // W7-11: scoring delegated to the named DemandScoringPolicy so the
            // per-signal weights are documented + tunable in one place.
            var signals = new DemandSignals(
                MonthlyViews: monthly.Count,
                MonthlyFavorites: favorites,
                MonthlyInquiries: inquiries,
                MonthlyShowings: showings,
                MonthlyFinancingInquiries: financing);
            var engagement = _scoring.CalculateEngagementScore(signals);
            var conversion = _scoring.CalculateConversionScore(signals);

            if (!existing.TryGetValue(listingId, out var metrics))
            {
                metrics = new ListingMetrics
                {
                    BoatListingId = listingId,
                    CreatedAt = now,
                };
                _context.ListingMetrics.Add(metrics);
                created++;
            }
            else
            {
                updated++;
            }

            metrics.WeeklyViews = weekly;
            metrics.MonthlyViews = monthly.Count;
            metrics.FavoriteCount = favorites;
            metrics.ContactBrokerCount = inquiries;
            metrics.EngagementScore = Math.Round(engagement, 2);
            metrics.ConversionScore = Math.Round(conversion, 2);
            if (monthly.LastViewed != default) metrics.LastViewedAt = monthly.LastViewed;
            metrics.LastUpdatedAt = now;
        }

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation(
            "ListingDemandSnapshotJob: refreshed {Updated} existing and created {Created} new ListingMetrics rows",
            updated, created);
    }
}
