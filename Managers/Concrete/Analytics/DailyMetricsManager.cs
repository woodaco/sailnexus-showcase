using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Returns daily-aggregated metrics series over a configurable window,
/// optionally scoped to a segment. Reads from pre-aggregated
/// <c>DailyMetrics</c> unfiltered, computes on-the-fly when segmented.
/// Split out of the old god <c>AnalyticsManager.UserKpis</c> partial
/// (which co-located GetDailyMetricsAsync alongside KPI logic) for T-0688 Wave C.
/// </summary>
public sealed class DailyMetricsManager : IDailyMetricsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<DailyMetricsManager> _logger;

    public DailyMetricsManager(
        SailboatNexusContext context,
        ILogger<DailyMetricsManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Returns a 90-day daily-metrics series. When no segment is supplied,
    /// reads from the pre-aggregated <c>DailyMetrics</c> table. When a segment
    /// is supplied, computes the rollup on-the-fly from <c>BoatListings</c>
    /// + <c>PriceHistories</c> restricted to listings matching the filter.
    /// </summary>
    public async Task<List<DailyMetricsDto>> GetDailyMetricsAsync(int days, SegmentFilter? segment, CancellationToken cancellationToken = default)
    {
        if (days < 1) days = 1;
        if (days > 365) days = 365;

        var fromDate = DateTime.UtcNow.Date.AddDays(-days);

        if (segment == null)
        {
            return await _context.DailyMetrics
                .AsNoTracking()
                .Where(m => m.Date >= fromDate)
                .OrderBy(m => m.Date)
                .Select(m => new DailyMetricsDto
                {
                    Date = m.Date,
                    AveragePrice = m.AveragePrice,
                    TotalListings = m.TotalListings,
                    NewListings = m.NewListings,
                    PriceChanges = m.PriceChanges,
                    AverageLength = m.AverageLength
                })
                .ToListAsync(cancellationToken);
        }

        // Segmented path: compute from raw data. We need per-day active-counts
        // and average prices over the segment's listings.
        var segmentedIds = await AnalyticsSegmentFilter.Apply(_context.BoatListings.AsQueryable(), segment)
            .Where(bl => bl.FirstSeenDate <= DateTime.UtcNow)
            .Select(bl => new { bl.Id, bl.FirstSeenDate, bl.LengthOverall })
            .ToListAsync(cancellationToken);

        if (segmentedIds.Count == 0) return new List<DailyMetricsDto>();

        var ids = segmentedIds.Select(s => s.Id).ToHashSet();
        var avgLength = segmentedIds
            .Where(s => s.LengthOverall.HasValue)
            .Select(s => (double)s.LengthOverall!.Value)
            .DefaultIfEmpty(0)
            .Average();

        var priceRows = await _context.PriceHistories
            .AsNoTracking()
            .Where(ph => ids.Contains(ph.BoatListingId) && ph.RecordedDate >= fromDate)
            .Select(ph => new { ph.BoatListingId, ph.Price, Date = ph.RecordedDate.Date })
            .ToListAsync(cancellationToken);

        var byDay = priceRows
            .GroupBy(p => p.Date)
            .ToDictionary(g => g.Key, g => new
            {
                Avg = g.Average(x => x.Price),
                PriceChanges = g.Count()
            });

        var rows = new List<DailyMetricsDto>();
        for (var d = fromDate; d <= DateTime.UtcNow.Date; d = d.AddDays(1))
        {
            var activeThat = segmentedIds.Count(s => s.FirstSeenDate.Date <= d);
            var newThat = segmentedIds.Count(s => s.FirstSeenDate.Date == d);
            byDay.TryGetValue(d, out var pd);
            rows.Add(new DailyMetricsDto
            {
                Date = d,
                AveragePrice = pd?.Avg ?? 0m,
                TotalListings = activeThat,
                NewListings = newThat,
                PriceChanges = pd?.PriceChanges ?? 0,
                AverageLength = (decimal)avgLength
            });
        }
        return rows;
    }
}
