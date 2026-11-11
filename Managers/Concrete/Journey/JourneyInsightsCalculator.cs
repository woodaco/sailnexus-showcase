using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey;

/// <summary>
/// Computes aggregate stats and templated narrative strings for the Voyage
/// Insights view. Pure — no database access, no LLM, deterministic output.
/// </summary>
public class JourneyInsightsCalculator
{
    private const double EarthRadiusNauticalMiles = 3440.065;

    private static readonly string[] DayNames =
    {
        "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
    };

    public JourneyInsights Calculate(IReadOnlyList<JourneyEvent> events) =>
        Calculate(events, voyageStartedAt: null);

    /// <summary>
    /// W8-3: variant that anchors the story paragraph + voyage start date on
    /// an explicit minimum timestamp rather than the earliest visible event.
    /// Without this, the story paragraph drifts every time the event budget
    /// truncates an old event off the back of the list.
    /// </summary>
    public JourneyInsights Calculate(IReadOnlyList<JourneyEvent> events, DateTime? voyageStartedAt)
    {
        var insights = new JourneyInsights
        {
            TotalEvents = events.Count,
        };

        if (events.Count == 0)
        {
            return insights;
        }

        // ── Distance (Haversine along waypoint sequence) ──────────
        var waypoints = events
            .Where(e => e.Location?.Latitude.HasValue == true && e.Location.Longitude.HasValue)
            .OrderBy(e => e.Timestamp)
            .ToList();
        double totalMiles = 0;
        for (var i = 1; i < waypoints.Count; i++)
        {
            totalMiles += Haversine(
                (double)waypoints[i - 1].Location!.Latitude!.Value,
                (double)waypoints[i - 1].Location!.Longitude!.Value,
                (double)waypoints[i].Location!.Latitude!.Value,
                (double)waypoints[i].Location!.Longitude!.Value);
        }
        insights.TotalNauticalMiles = Math.Round(totalMiles, 1);

        // ── Distinct ports ────────────────────────────────────────
        var ports = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in events)
        {
            var name = e.Location?.DisplayName ?? e.Location?.MarinaName ?? e.Location?.City;
            if (!string.IsNullOrWhiteSpace(name)) ports.Add(name);
        }
        insights.PortsVisited = ports.Count;

        // ── Days at sea (distinct calendar days in UTC) ───────────
        var days = new HashSet<DateTime>();
        foreach (var e in events)
        {
            days.Add(e.Timestamp.Date);
        }
        insights.DaysAtSea = days.Count;

        // ── Most active day of week + hour block ──────────────────
        var dayBuckets = new int[7];
        var hourBuckets = new int[8]; // 3-hour blocks
        foreach (var e in events)
        {
            dayBuckets[(int)e.Timestamp.DayOfWeek]++;
            hourBuckets[e.Timestamp.Hour / 3]++;
        }
        var topDayIdx = Array.IndexOf(dayBuckets, dayBuckets.Max());
        if (dayBuckets[topDayIdx] > 0)
        {
            insights.ActiveDayOfWeek = DayNames[topDayIdx];
        }
        var topHourIdx = Array.IndexOf(hourBuckets, hourBuckets.Max());
        if (hourBuckets[topHourIdx] > 0)
        {
            var fromHour = topHourIdx * 3;
            var toHour = fromHour + 3;
            insights.ActiveHourBlock = $"{fromHour:00}:00–{toHour:00}:00";
        }

        // ── Category counts ───────────────────────────────────────
        foreach (var e in events)
        {
            var key = e.Category.ToString();
            insights.CategoryCounts[key] = insights.CategoryCounts.GetValueOrDefault(key, 0) + 1;
        }

        // ── Narrative lines ───────────────────────────────────────
        var lines = new List<string>();

        if (insights.TotalNauticalMiles > 0)
        {
            lines.Add($"Your voyage has covered {insights.TotalNauticalMiles:N0} nautical miles across {insights.PortsVisited} ports.");
        }

        var favoriteCount = events.Count(e => e.Type == JourneyEventType.BoatFavorited);
        var viewCount = events.Count(e => e.Type == JourneyEventType.BoatViewed);
        if (viewCount > 0 && favoriteCount > 0)
        {
            var ratio = (double)viewCount / Math.Max(1, favoriteCount);
            lines.Add($"You view roughly {ratio:0.#} vessels for every one you drop anchor on.");
        }

        // Average time from first view to favorite for boats where both happened.
        var viewByBoat = events
            .Where(e => e.Type == JourneyEventType.BoatViewed && e.Boat?.BoatListingId is not null)
            .GroupBy(e => e.Boat!.BoatListingId)
            .ToDictionary(g => g.Key, g => g.Min(e => e.Timestamp));
        var favoriteByBoat = events
            .Where(e => e.Type == JourneyEventType.BoatFavorited && e.Boat?.BoatListingId is not null)
            .GroupBy(e => e.Boat!.BoatListingId)
            .ToDictionary(g => g.Key, g => g.Min(e => e.Timestamp));
        var deltas = new List<double>();
        foreach (var (id, favTime) in favoriteByBoat)
        {
            if (viewByBoat.TryGetValue(id, out var viewTime) && viewTime <= favTime)
            {
                deltas.Add((favTime - viewTime).TotalDays);
            }
        }
        if (deltas.Count > 0)
        {
            var avgDays = deltas.Average();
            if (avgDays < 1)
            {
                lines.Add($"Your average time from first sighting to dropping anchor is under a day.");
            }
            else
            {
                lines.Add($"Your average time from first sighting to dropping anchor is {avgDays:0.#} days.");
            }
        }

        if (insights.ActiveDayOfWeek is not null)
        {
            var dayPct = Math.Round(100.0 * dayBuckets[topDayIdx] / insights.TotalEvents);
            lines.Add($"You're most active on {insights.ActiveDayOfWeek}s ({dayPct}% of all activity).");
        }

        if (insights.ActiveHourBlock is not null)
        {
            lines.Add($"Your prime hunting hours are {insights.ActiveHourBlock}.");
        }

        // Hails → boardings → sea trial funnel bullet.
        var hails = events.Count(e => e.Type == JourneyEventType.BrokerInquirySent);
        var boardings = events.Count(e => e.Type == JourneyEventType.ShowingRequested);
        var seaTrials = events.Count(e => e.Type == JourneyEventType.SurveyRequested);
        if (hails > 0)
        {
            lines.Add($"{hails} broker hails → {boardings} boarding parties → {seaTrials} sea trials.");
        }

        insights.NarrativeLines = lines;
        insights.StoryParagraph = BuildStoryParagraph(events, insights, hails, boardings, seaTrials, voyageStartedAt);
        return insights;
    }

    /// <summary>
    /// Builds a single captain's-log-style paragraph from the event stream.
    /// Templated, deterministic, no LLM. The goal is a human-readable story
    /// beat — one paragraph that makes a user feel their journey has shape.
    /// </summary>
    private static string BuildStoryParagraph(
        IReadOnlyList<JourneyEvent> events,
        JourneyInsights insights,
        int hails,
        int boardings,
        int seaTrials,
        DateTime? voyageStartedAt)
    {
        if (events.Count == 0)
        {
            return "The voyage has not yet begun. Cast off when you're ready — the sea is wide.";
        }

        // W8-3: anchor on the explicit voyage-start date (User.CreatedDate, queried
        // separately by JourneyManager) so the paragraph doesn't drift when the
        // event-budget truncate drops the oldest visible events.
        var first = events.MinBy(e => e.Timestamp)!;
        var anchorTimestamp = voyageStartedAt ?? first.Timestamp;
        var startDate = anchorTimestamp.ToString("MMMM yyyy");
        var firstPort = first.Location?.DisplayName ?? first.Location?.City ?? null;
        var startPhrase = firstPort is { Length: > 0 }
            ? $"Your voyage cast off in {firstPort} in {startDate}"
            : $"Your voyage cast off in {startDate}";

        var parts = new List<string> { startPhrase };

        if (insights.PortsVisited > 1)
        {
            parts.Add($"and has touched {insights.PortsVisited} ports across {insights.TotalNauticalMiles:N0} nautical miles of charted water");
        }
        else if (insights.TotalNauticalMiles > 0)
        {
            parts.Add($"and has covered {insights.TotalNauticalMiles:N0} nautical miles of charted water");
        }

        var favoriteCount = events.Count(e => e.Type == JourneyEventType.BoatFavorited);
        var viewCount = events.Count(e => e.Type == JourneyEventType.BoatViewed);
        if (favoriteCount > 0 || viewCount > 0)
        {
            parts.Add($". Along the way you've sighted {viewCount} vessels and dropped anchor on {favoriteCount}");
        }
        else
        {
            parts.Add(".");
        }

        if (hails > 0)
        {
            var funnelPhrase = $" {hails} broker{(hails == 1 ? " has" : "s have")} been hailed";
            if (boardings > 0)
            {
                funnelPhrase += $", {boardings} boarding part{(boardings == 1 ? "y" : "ies")} requested";
            }
            if (seaTrials > 0)
            {
                funnelPhrase += $", and {seaTrials} sea trial{(seaTrials == 1 ? "" : "s")} are in the logs";
            }
            funnelPhrase += ".";
            parts.Add(funnelPhrase);
        }
        else
        {
            parts.Add(" The fleet is still being scouted — no hails sent yet.");
        }

        if (insights.ActiveDayOfWeek is not null)
        {
            parts.Add($" {insights.ActiveDayOfWeek}s are the most active day aboard");
            if (insights.ActiveHourBlock is not null)
            {
                parts.Add($", with prime hunting hours around {insights.ActiveHourBlock}");
            }
            parts.Add(".");
        }

        return string.Concat(parts).Replace("  ", " ").Trim();
    }

    // ═══════════════════════════════════════════════════════════════════
    // Callouts — narrative annotations attached to points on the timeline.
    // ═══════════════════════════════════════════════════════════════════

    private const int ClusterMinEvents = 5;
    private static readonly TimeSpan ClusterWindow = TimeSpan.FromDays(3);
    private static readonly TimeSpan GapMinSpan = TimeSpan.FromDays(21);

    /// <summary>
    /// Walks the chronological event stream and emits narrative callouts the
    /// Event Ribbon and Story view render inline. Deterministic — given the
    /// same inputs, the same callouts come out in the same order.
    /// </summary>
    public List<JourneyCallout> BuildCallouts(
        IReadOnlyList<JourneyEvent> events,
        IReadOnlyList<JourneyStage> stages,
        IReadOnlyList<JourneyMilestone> milestones)
    {
        var callouts = new List<JourneyCallout>();
        if (events.Count == 0) return callouts;

        var chronological = events.OrderBy(e => e.Timestamp).ToList();

        // ── Clusters: sliding window of rolling-3-day activity bursts ─────
        // A cluster emits at most once per window; once consumed, the slider
        // moves past the window's end so we don't double-count overlapping
        // bursts.
        for (var i = 0; i < chronological.Count; i++)
        {
            var windowStart = chronological[i].Timestamp;
            var windowEnd = windowStart + ClusterWindow;
            var j = i;
            while (j < chronological.Count && chronological[j].Timestamp <= windowEnd) j++;
            var count = j - i;
            if (count >= ClusterMinEvents)
            {
                var ids = new List<string>(count);
                for (var k = i; k < j; k++) ids.Add(chronological[k].Id);
                var mid = chronological[i + count / 2].Timestamp;
                var dayCount = Math.Max(1, (int)Math.Ceiling((chronological[j - 1].Timestamp - windowStart).TotalDays));
                callouts.Add(new JourneyCallout
                {
                    Kind = JourneyCalloutKind.Cluster,
                    Timestamp = mid,
                    EventIds = ids,
                    Title = dayCount == 1
                        ? $"{count} entries in a single day"
                        : $"{count} entries across {dayCount} days",
                    Body = "A burst of activity — you were deep in the hunt.",
                    Icon = "Zap",
                    Accent = "ocean-400",
                });
                // Skip past this window so adjacent bursts don't also fire.
                i = j - 1;
            }
        }

        // ── Gaps: long stretches of quiet between events ──────────────────
        for (var i = 1; i < chronological.Count; i++)
        {
            var delta = chronological[i].Timestamp - chronological[i - 1].Timestamp;
            if (delta >= GapMinSpan)
            {
                var days = (int)Math.Round(delta.TotalDays);
                var mid = chronological[i - 1].Timestamp + TimeSpan.FromTicks(delta.Ticks / 2);
                callouts.Add(new JourneyCallout
                {
                    Kind = JourneyCalloutKind.Gap,
                    Timestamp = mid,
                    EventIds = new List<string> { chronological[i - 1].Id, chronological[i].Id },
                    Title = days >= 60 ? $"{days / 30} quiet months" : $"{days} quiet days",
                    Body = "The voyage paused — shore leave, reflection, or priorities elsewhere.",
                    Icon = "MoonStar",
                    Accent = "slate-400",
                });
            }
        }

        // ── Rituals: first-time significant events ────────────────────────
        TryAddRitual(callouts, chronological, JourneyEventType.BrokerInquirySent,
            "First broker hailed", "The first time you reached out — a real conversation begins.", "Phone", "orange-400");
        TryAddRitual(callouts, chronological, JourneyEventType.ShowingRequested,
            "First showing requested", "You asked to step aboard for the first time.", "DoorOpen", "emerald-400");
        TryAddRitual(callouts, chronological, JourneyEventType.ShowingCompleted,
            "First time boarding", "You physically met a boat. The voyage got real here.", "Sailboat", "emerald-400");
        TryAddRitual(callouts, chronological, JourneyEventType.SurveyRequested,
            "First survey requested", "Deep evaluation mode — serious interest.", "ClipboardCheck", "teal-400");
        TryAddRitual(callouts, chronological, JourneyEventType.FinancingInquirySent,
            "Financing explored", "You started lining up the capital. The horizon is closer.", "Banknote", "violet-400");

        // ── Pivot: user's favorite make shifted (detected across halves) ──
        var pivot = DetectFavoriteMakePivot(chronological);
        if (pivot is not null) callouts.Add(pivot);

        // ── Stage entries: ceremonial markers ─────────────────────────────
        foreach (var stage in stages.Where(s => s.IsReached && s.EnteredAt.HasValue && s.Code != JourneyStageCode.Dreaming))
        {
            callouts.Add(new JourneyCallout
            {
                Kind = JourneyCalloutKind.StageEnter,
                Timestamp = stage.EnteredAt!.Value,
                Title = $"Entered {stage.Name}",
                Body = stage.Description,
                Icon = "Flag",
                Accent = "aqua-400",
            });
        }

        // ── Milestones: unlocked commendations ────────────────────────────
        foreach (var m in milestones.Where(m => m.IsUnlocked && m.UnlockedAt.HasValue))
        {
            callouts.Add(new JourneyCallout
            {
                Kind = JourneyCalloutKind.Milestone,
                Timestamp = m.UnlockedAt!.Value,
                Title = m.Name,
                Body = m.Description,
                Icon = "Trophy",
                Accent = "amber-400",
            });
        }

        callouts.Sort((a, b) => a.Timestamp.CompareTo(b.Timestamp));
        return callouts;
    }

    private static void TryAddRitual(
        List<JourneyCallout> callouts,
        IReadOnlyList<JourneyEvent> chronological,
        JourneyEventType type,
        string title,
        string body,
        string icon,
        string accent)
    {
        var first = chronological.FirstOrDefault(e => e.Type == type);
        if (first is null) return;
        callouts.Add(new JourneyCallout
        {
            Kind = JourneyCalloutKind.Ritual,
            Timestamp = first.Timestamp,
            EventIds = new List<string> { first.Id },
            Title = title,
            Body = body,
            Icon = icon,
            Accent = accent,
        });
    }

    private static JourneyCallout? DetectFavoriteMakePivot(IReadOnlyList<JourneyEvent> chronological)
    {
        var favorites = chronological
            .Where(e => e.Type == JourneyEventType.BoatFavorited && !string.IsNullOrEmpty(e.Boat?.Make))
            .ToList();
        if (favorites.Count < 6) return null;
        var half = favorites.Count / 2;
        var earlyMake = favorites.Take(half)
            .GroupBy(e => e.Boat!.Make, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .First().Key;
        var lateMake = favorites.Skip(half)
            .GroupBy(e => e.Boat!.Make, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count())
            .First().Key;
        if (string.Equals(earlyMake, lateMake, StringComparison.OrdinalIgnoreCase)) return null;
        return new JourneyCallout
        {
            Kind = JourneyCalloutKind.Pivot,
            Timestamp = favorites[half].Timestamp,
            Title = $"From {earlyMake} to {lateMake}",
            Body = $"Your taste shifted mid-voyage — you moved from {earlyMake} to {lateMake}.",
            Icon = "Compass",
            Accent = "rose-400",
        };
    }

    private static double Haversine(double lat1, double lng1, double lat2, double lng2)
    {
        var φ1 = ToRadians(lat1);
        var φ2 = ToRadians(lat2);
        var Δφ = ToRadians(lat2 - lat1);
        var Δλ = ToRadians(lng2 - lng1);
        var a = Math.Sin(Δφ / 2) * Math.Sin(Δφ / 2) +
                Math.Cos(φ1) * Math.Cos(φ2) *
                Math.Sin(Δλ / 2) * Math.Sin(Δλ / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusNauticalMiles * c;
    }

    private static double ToRadians(double deg) => deg * Math.PI / 180.0;
}
