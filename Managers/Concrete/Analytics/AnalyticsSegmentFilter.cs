using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Translates a <see cref="SegmentFilter"/> record into a BoatListing LINQ
/// predicate. Shared by every analytics manager that supports segment-scoped
/// queries (T-0688 Wave C split of the old god <c>AnalyticsManager</c>).
/// All predicates are translatable to SQL — no client-side evaluation.
/// </summary>
internal static class AnalyticsSegmentFilter
{
    public static IQueryable<BoatListing> Apply(
        IQueryable<BoatListing> q,
        SegmentFilter? segment)
    {
        if (segment == null) return q;

        if (!string.IsNullOrWhiteSpace(segment.Make))
            q = q.Where(bl => bl.Make == segment.Make);
        if (!string.IsNullOrWhiteSpace(segment.Model))
            q = q.Where(bl => bl.Model == segment.Model);
        if (segment.MinLength.HasValue)
            q = q.Where(bl => bl.LengthOverall != null && bl.LengthOverall >= segment.MinLength);
        if (segment.MaxLength.HasValue)
            q = q.Where(bl => bl.LengthOverall != null && bl.LengthOverall <= segment.MaxLength);
        if (segment.MinYear.HasValue)
            q = q.Where(bl => bl.Year != null && bl.Year >= segment.MinYear);
        if (segment.MaxYear.HasValue)
            q = q.Where(bl => bl.Year != null && bl.Year <= segment.MaxYear);
        if (segment.MinPrice.HasValue)
            q = q.Where(bl => bl.Price >= segment.MinPrice);
        if (segment.MaxPrice.HasValue)
            q = q.Where(bl => bl.Price <= segment.MaxPrice);
        if (!string.IsNullOrWhiteSpace(segment.Location))
            q = q.Where(bl => bl.State == segment.Location || bl.City == segment.Location);

        return q;
    }
}
