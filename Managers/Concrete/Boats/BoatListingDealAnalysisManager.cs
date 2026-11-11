using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Boats;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Boats;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Listings;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Deal-score analysis: single-listing, batched (for /app/deals), and the
/// top-deals leaderboard. Behavior-preserving lift from
/// <c>BoatListingsManager.Lifecycle.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingDealAnalysisManager : IBoatListingDealAnalysisManager
{
    private readonly IListingRepository _listingRepository;
    private readonly IDealAnalysisEngine _dealAnalysisEngine;
    private readonly SailboatNexusContext _context;

    public BoatListingDealAnalysisManager(
        IListingRepository listingRepository,
        IDealAnalysisEngine dealAnalysisEngine,
        SailboatNexusContext context)
    {
        _listingRepository = listingRepository;
        _dealAnalysisEngine = dealAnalysisEngine;
        _context = context;
    }

    public async Task<DealAnalysisResult> GetDealAnalysisAsync(int id, CancellationToken ct = default)
    {
        var boat = await _listingRepository.GetByIdAsync(id);
        if (boat == null)
        {
            throw new ArgumentException($"Boat with ID {id} not found.");
        }

        return await _dealAnalysisEngine.GenerateDealAnalysisAsync(boat, ct);
    }

    public async Task<DealAnalysisBatchResponse> GetDealAnalysesBatchAsync(
        IEnumerable<int> listingIds,
        bool tierAllowed,
        CancellationToken ct = default)
    {
        // Preserve caller-supplied order, drop duplicates, drop non-positive
        // ids so a stray 0/-1 in the payload doesn't poison the DB query.
        var orderedIds = listingIds?
            .Where(id => id > 0)
            .Distinct()
            .ToList() ?? new List<int>();

        var response = new DealAnalysisBatchResponse
        {
            TierAllowed = tierAllowed,
        };

        if (orderedIds.Count == 0)
        {
            return response;
        }

        // Tier-denied short-circuit: no DB hit, no engine call, no leaked
        // analysis. Caller still gets one row per requested id so the UI
        // can render its mixed/all-denied state deterministically.
        if (!tierAllowed)
        {
            response.Items = orderedIds
                .Select(id => new DealAnalysisBatchItem
                {
                    ListingId = id,
                    Status = DealAnalysisAccessStatus.DeniedTier,
                })
                .ToList();
            response.DeniedTierCount = orderedIds.Count;
            return response;
        }

        // Single DB roundtrip for the entire batch.
        var listings = await _listingRepository.GetByIdsAsync(orderedIds);
        var byId = listings.ToDictionary(l => l.Id);

        // Phase 1 (sequential, DbContext-bound): pre-compute every boat's
        // score, $/ft, vs-market, and price-history fields. The engine touches
        // the scoped SailboatNexusContext during scoring/segment lookup, so
        // these calls cannot overlap without tripping EF Core's "second
        // operation on the same context" guard.
        //
        // Phase 2 (parallel, LLM-bound): the LLM narrative generation is the
        // dominant cost (per-call HTTP roundtrip to llama-server, ~2-3s each
        // even on small models). Issue them concurrently so the page-load
        // wall-clock scales with the slowest single call, not the sum. This
        // collapses /app/deals from ~25s on a 9-listing catalog down to
        // ~3s — matching the observed single-card analysis latency.
        var pending = new List<(int Id, BoatListing Boat, DealAnalysisResult Result)>(orderedIds.Count);

        foreach (var id in orderedIds)
        {
            ct.ThrowIfCancellationRequested();

            if (!byId.TryGetValue(id, out var boat))
            {
                response.Items.Add(new DealAnalysisBatchItem
                {
                    ListingId = id,
                    Status = DealAnalysisAccessStatus.NotFound,
                });
                response.NotFoundCount++;
                continue;
            }

            var skeleton = await _dealAnalysisEngine.GenerateDealAnalysisSkeletonAsync(boat, ct);
            pending.Add((id, boat, skeleton));
        }

        // Run the LLM narrative step for every boat in parallel. The engine's
        // LLM path is self-contained (no DbContext access) so concurrent calls
        // are safe. Failures inside a single boat fall back to the deterministic
        // template narrative — Task.WhenAll surfaces the slowest call's wall
        // clock, not the sum.
        await Task.WhenAll(pending.Select(p =>
            _dealAnalysisEngine.PopulateNarrativeAsync(p.Boat, p.Result, ct)));

        foreach (var (id, _, result) in pending)
        {
            response.Items.Add(new DealAnalysisBatchItem
            {
                ListingId = id,
                Status = DealAnalysisAccessStatus.Allowed,
                Analysis = result,
            });
            response.AllowedCount++;
        }

        return response;
    }

    public async Task<List<TopDealDto>> GetTopDealsAsync(int limit = 20, decimal? minScore = null, CancellationToken ct = default)
    {
        if (limit < 1) limit = 1;
        if (limit > 100) limit = 100;

        var nowUtc = DateTime.UtcNow;
        var thirtyDaysAgo = nowUtc.AddDays(-30);

        var query = _context.BoatListings
            .AsNoTracking()
            .Where(b => b.IsActive && !b.IsDeleted && b.DealScore != null && b.Price > 0m)
            .PubliclyVisible(); // S22 (FIND-085): public catalogue only

        if (minScore.HasValue)
        {
            query = query.Where(b => b.DealScore >= minScore);
        }

        var topListings = await query
            .OrderByDescending(b => b.DealScore)
            .Take(limit)
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.Make,
                b.Model,
                b.Year,
                b.LengthOverall,
                b.Price,
                b.DealScore,
                b.MainImageUrl,
                b.FirstSeenDate,
                b.LastUpdatedDate,
                b.AuthenticityScore
            })
            .ToListAsync(ct);

        if (topListings.Count == 0) return new List<TopDealDto>();

        var ids = topListings.Select(t => t.Id).ToList();

        // Detect recent (≤30d) price reductions. PriceHistory stores one
        // point-in-time Price per snapshot row — there is no OldPrice column
        // (it's [NotMapped] + Ignore()d), so a "reduction" must be derived by
        // comparing snapshots: the latest in-window price is below some earlier
        // in-window price. Project mapped columns only (Price, RecordedDate),
        // then group in memory — referencing OldPrice in the EF query threw
        // "could not be translated" and 500'd the whole endpoint.
        var window = await _context.PriceHistories
            .AsNoTracking()
            .Where(p => ids.Contains(p.BoatListingId)
                     && p.RecordedDate >= thirtyDaysAgo
                     && p.Price > 0m)
            .Select(p => new { p.BoatListingId, p.Price, p.RecordedDate })
            .ToListAsync(ct);

        var reducedSet = window
            .GroupBy(p => p.BoatListingId)
            .Where(g =>
            {
                var ordered = g.OrderBy(p => p.RecordedDate).ToList();
                var latest = ordered[^1].Price;
                return ordered.Any(p => p.Price > latest);
            })
            .Select(g => g.Key)
            .ToHashSet();

        return topListings.Select(t => new TopDealDto
        {
            BoatListingId = t.Id,
            Title = t.Title,
            Make = t.Make,
            Model = t.Model,
            Year = t.Year,
            LengthOverall = t.LengthOverall,
            Price = t.Price,
            DealScore = t.DealScore ?? 0m,
            PricePerFoot = t.LengthOverall is > 0m ? Math.Round(t.Price / t.LengthOverall.Value, 2) : null,
            PrimaryImageUrl = t.MainImageUrl,
            FirstSeenDate = t.FirstSeenDate,
            LastUpdatedDate = t.LastUpdatedDate,
            DaysOnMarket = (int)Math.Max(0, (nowUtc - t.FirstSeenDate).TotalDays),
            HasRecentPriceReduction = reducedSet.Contains(t.Id),
            AuthenticityScore = t.AuthenticityScore
        }).ToList();
    }
}
