namespace SailNexus.DTOs.Common;

/// <summary>
/// Helpers for applying pagination consistently to controller list endpoints.
///
/// Used by T-0276 — all list-returning controller actions must accept page/pageSize
/// (or apply a hard cap) and return a bounded result. Default page size is 25,
/// hard maximum is 200 per spec; individual endpoints may tighten the max.
/// </summary>
public static class PagedResultExtensions
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 200;

    /// <summary>
    /// Clamp page / pageSize to the valid range (page &gt;= 1, 1 &lt;= pageSize &lt;= maxPageSize).
    /// </summary>
    public static (int page, int pageSize) NormalizePaging(int page, int pageSize, int maxPageSize = MaxPageSize)
    {
        if (maxPageSize <= 0) maxPageSize = MaxPageSize;
        var normalizedPage = page < 1 ? 1 : page;
        var normalizedSize = pageSize <= 0 ? DefaultPageSize : pageSize;
        if (normalizedSize > maxPageSize) normalizedSize = maxPageSize;
        return (normalizedPage, normalizedSize);
    }

    /// <summary>
    /// Paginate an in-memory list. Use for endpoints where the underlying manager
    /// returns the full collection and pagination must be applied at the controller boundary.
    /// </summary>
    public static PagedResult<T> ToPagedResult<T>(this IEnumerable<T> source, int page, int pageSize, int maxPageSize = MaxPageSize)
    {
        var (p, s) = NormalizePaging(page, pageSize, maxPageSize);
        var list = source as IReadOnlyList<T> ?? source.ToList();
        var total = list.Count;
        var items = list.Skip((p - 1) * s).Take(s).ToList();
        return PagedResult<T>.Create(items, total, p, s);
    }
}
