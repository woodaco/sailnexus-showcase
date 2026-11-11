using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Abstract.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Single-method resolver translating a saved-search id into a
/// <see cref="SegmentFilter"/> for the authenticated user. Split out of the
/// old god <c>AnalyticsManager.UserKpis</c> partial (T-0688 Wave C).
///
/// Consumed by every analytics controller endpoint that takes an optional
/// <c>savedSearchId</c> query param, plus <c>MarketController</c> for the
/// market-context narrative segment scoping.
/// </summary>
public sealed class SegmentFilterResolver : ISegmentFilterResolver
{
    private readonly SailboatNexusContext _context;

    public SegmentFilterResolver(SailboatNexusContext context)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public async Task<SegmentFilter?> LoadSegmentFilterAsync(int userId, int savedSearchId, CancellationToken cancellationToken = default)
    {
        var s = await _context.SavedSearches
            .AsNoTracking()
            .Where(x => x.Id == savedSearchId && x.UserId == userId && x.IsActive)
            .Select(x => new
            {
                x.Id, x.Name, x.Make, x.Model,
                x.MinLength, x.MaxLength, x.MinYear, x.MaxYear,
                x.MinPrice, x.MaxPrice, x.Location
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (s == null) return null;

        return new SegmentFilter(
            s.Id,
            s.Name,
            s.Make,
            s.Model,
            s.MinLength,
            s.MaxLength,
            s.MinYear,
            s.MaxYear,
            s.MinPrice,
            s.MaxPrice,
            s.Location);
    }
}
