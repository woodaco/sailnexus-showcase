using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey.Collectors;

/// <summary>
/// Projects <c>SearchActivities</c> rows into <see cref="JourneyEventType.SearchPerformed"/>
/// or <see cref="JourneyEventType.NaturalLanguageSearch"/> events depending on the
/// <see cref="SailNexus.Models.Analytics.SearchActivity.SearchType"/> string.
///
/// Note: unlike most activity tables, <c>SearchActivity.UserId</c> is the AspNetUserId
/// string (identity user id), not the internal <c>User.Id</c> int. We therefore filter
/// by <paramref name="aspNetUserId"/> here.
/// </summary>
public class SearchActivityCollector : IJourneyEventCollector
{
    private readonly SailboatNexusContext _context;

    public SearchActivityCollector(SailboatNexusContext context)
    {
        _context = context;
    }

    public IReadOnlyCollection<JourneyEventType> HandledTypes { get; } = new[]
    {
        JourneyEventType.SearchPerformed,
        JourneyEventType.NaturalLanguageSearch,
    };

    public async Task<IReadOnlyList<JourneyEvent>> CollectAsync(
        int userId,
        string aspNetUserId,
        DateTime? since,
        DateTime? until,
        int limit,
        JourneyCollectorFilter filter,
        CancellationToken ct)
    {
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return Array.Empty<JourneyEvent>();
        }

        // Search activity events carry no ThreadKey at all (free-text searches
        // aren't tied to a boat or a saved-search id). Any filter excludes us.
        if (filter.HasAny)
        {
            return Array.Empty<JourneyEvent>();
        }

        var query = _context.SearchActivities
            .AsNoTracking()
            .Where(s => s.UserId == aspNetUserId);

        if (since.HasValue)
        {
            query = query.Where(s => s.SearchDate >= since.Value);
        }

        if (until.HasValue)
        {
            query = query.Where(s => s.SearchDate < until.Value);
        }

        var rows = await query
            .OrderByDescending(s => s.SearchDate)
            .Take(limit)
            .Select(s => new
            {
                s.Id,
                s.SearchDate,
                s.SearchQuery,
                s.SearchType,
                s.ResultCount,
            })
            .ToListAsync(ct);

        var events = new List<JourneyEvent>(rows.Count);
        foreach (var row in rows)
        {
            var isNaturalLanguage = string.Equals(
                row.SearchType, "Natural Language", StringComparison.OrdinalIgnoreCase);

            var type = isNaturalLanguage
                ? JourneyEventType.NaturalLanguageSearch
                : JourneyEventType.SearchPerformed;

            var query_ = string.IsNullOrWhiteSpace(row.SearchQuery)
                ? "(filters only)"
                : row.SearchQuery.Length > 80
                    ? row.SearchQuery[..80] + "…"
                    : row.SearchQuery;

            var title = isNaturalLanguage
                ? $"Called out \u201C{query_}\u201D"
                : $"Scanned the horizon for \u201C{query_}\u201D";

            var subtitle = row.ResultCount switch
            {
                0 => "No vessels in view",
                1 => "1 vessel in view",
                _ => $"{row.ResultCount} vessels in view",
            };

            var evt = new JourneyEvent
            {
                Id = $"search:{row.Id}",
                Type = type,
                Timestamp = DateTime.SpecifyKind(row.SearchDate, DateTimeKind.Utc),
                Title = title,
                Subtitle = subtitle,
                Metadata =
                {
                    [JourneyEventMetadataKeys.SearchQuery] = row.SearchQuery,
                    [JourneyEventMetadataKeys.ResultCount] = row.ResultCount,
                },
                ActionUrl = "/app/boat-listings",
            };

            JourneyEventMetadata.Apply(evt);
            events.Add(evt);
        }

        return events;
    }
}
