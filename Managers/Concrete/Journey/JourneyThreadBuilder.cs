using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey;

/// <summary>
/// Groups raw events into story-arc threads:
///  - <c>boat:{id}</c> — all events touching one BoatListing (micro-journey)
///  - <c>search:{id}</c> — all events spawned by one SavedSearch
///
/// Threads are returned newest-first by most-recent event timestamp, capped
/// to keep the UI manageable. Each thread knows its own furthest stage so the
/// Threads view can render per-thread funnel badges.
/// </summary>
public class JourneyThreadBuilder
{
    private const int MaxThreads = 30;

    private readonly JourneyStageCalculator _stageCalculator;

    public JourneyThreadBuilder(JourneyStageCalculator stageCalculator)
    {
        _stageCalculator = stageCalculator;
    }

    public List<JourneyThread> Build(IReadOnlyList<JourneyEvent> events)
    {
        var byKey = new Dictionary<string, List<JourneyEvent>>();
        foreach (var e in events)
        {
            if (string.IsNullOrEmpty(e.ThreadKey)) continue;
            if (!byKey.TryGetValue(e.ThreadKey, out var list))
            {
                list = new List<JourneyEvent>();
                byKey[e.ThreadKey] = list;
            }
            list.Add(e);
        }

        var threads = new List<JourneyThread>(byKey.Count);
        foreach (var (key, group) in byKey)
        {
            var kind = key.StartsWith("boat:", StringComparison.OrdinalIgnoreCase) ? "boat"
                     : key.StartsWith("search:", StringComparison.OrdinalIgnoreCase) ? "search"
                     : "other";

            var sorted = group.OrderByDescending(e => e.Timestamp).ToList();
            var (_, stage) = _stageCalculator.Calculate(sorted);

            threads.Add(new JourneyThread
            {
                ThreadKey = key,
                ThreadKind = kind,
                Title = BuildTitle(kind, sorted),
                EventIds = sorted.Select(e => e.Id).ToList(),
                StageCode = stage,
                Summary = BuildSummary(sorted),
                EventCount = sorted.Count,
            });
        }

        return threads
            .OrderByDescending(t => LatestTimestamp(t, byKey))
            .Take(MaxThreads)
            .ToList();
    }

    private static DateTime LatestTimestamp(JourneyThread thread, Dictionary<string, List<JourneyEvent>> byKey)
    {
        if (byKey.TryGetValue(thread.ThreadKey, out var list) && list.Count > 0)
        {
            return list.Max(e => e.Timestamp);
        }
        return DateTime.MinValue;
    }

    private static string BuildTitle(string kind, IReadOnlyList<JourneyEvent> sorted)
    {
        if (kind == "boat")
        {
            var first = sorted.FirstOrDefault(e => e.Boat?.Title is { Length: > 0 });
            return first?.Boat?.Title ?? "Boat thread";
        }
        if (kind == "search")
        {
            var first = sorted.FirstOrDefault(e => e.Search?.Name is { Length: > 0 });
            return first?.Search?.Name is { Length: > 0 } name ? $"Search: {name}" : "Saved search";
        }
        return "Thread";
    }

    private static string BuildSummary(IReadOnlyList<JourneyEvent> sorted)
    {
        var interactionCount = sorted.Count;
        var categories = sorted.Select(e => e.Category).Distinct().Count();
        var latest = sorted.First();
        var latestLabel = latest.Title;
        return $"{interactionCount} {(interactionCount == 1 ? "entry" : "entries")} across {categories} categ{(categories == 1 ? "ory" : "ories")} · latest: {latestLabel}";
    }
}
