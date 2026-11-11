using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey;

/// <summary>
/// Auto-detects the user's current voyage stage from a collected event list.
/// Stages progress monotonically: the highest-reached stage whose rule fires
/// becomes the current stage. Returns the full 9-stage ladder with entry
/// timestamps for the ones the user has crossed.
/// </summary>
public class JourneyStageCalculator
{
    /// <summary>
    /// Ordered rules. A stage is "reached" as soon as its rule returns a
    /// non-null timestamp for the earliest qualifying event.
    /// </summary>
    private static readonly StageRule[] Rules =
    {
        new(JourneyStageCode.Dreaming, "Dreaming",
            "Imagining the voyage. Early exploration, no firm direction yet.",
            events => events.Count > 0 ? events.Min(e => e.Timestamp) : null),

        new(JourneyStageCode.LeftHarbor, "Left Harbor",
            "Signed in and cast off. Lines dropped.",
            events => EarliestOf(events, JourneyEventType.SearchPerformed, JourneyEventType.NaturalLanguageSearch, JourneyEventType.AccountCreated)),

        new(JourneyStageCode.Exploring, "Exploring",
            "Scanning the horizon — five or more vessels viewed.",
            events => NthOf(events, 5, JourneyEventType.BoatViewed)),

        new(JourneyStageCode.Shortlisting, "Shortlisting",
            "First anchor dropped. At least one boat favorited.",
            events => EarliestOf(events, JourneyEventType.BoatFavorited)),

        new(JourneyStageCode.Narrowing, "Narrowing",
            "Standing orders posted. Saved searches and price alerts are working.",
            events =>
            {
                var search = EarliestOf(events, JourneyEventType.SearchSaved);
                var alert = EarliestOf(events, JourneyEventType.PriceAlertCreated, JourneyEventType.SmartAlertCreated);
                return search is not null && alert is not null
                    ? (search > alert ? search : alert)
                    : null;
            }),

        new(JourneyStageCode.Hailing, "Hailing",
            "Contact made. At least one boat actively pursued or broker hailed.",
            events =>
            {
                // Fires on either an explicit broker contact OR a user flipping
                // any favorite to Pursuing via the InterestStatusChanged event.
                // Iteration 2: the cockpit hook promotes stage on intent, not
                // just on action, so the globe reflects the user's real state
                // the moment they commit.
                var hail = EarliestOf(events, JourneyEventType.BrokerInquirySent);
                var pursuit = events
                    .Where(e => e.Type == JourneyEventType.InterestStatusChanged
                        && e.Metadata is not null
                        && e.Metadata.TryGetValue("status", out var v)
                        && v is int s && s == (int)Models.Listings.InterestStatus.Pursuing)
                    .Select(e => (DateTime?)e.Timestamp)
                    .DefaultIfEmpty(null)
                    .Min();
                return hail is null
                    ? pursuit
                    : pursuit is null
                        ? hail
                        : (hail < pursuit ? hail : pursuit);
            }),

        new(JourneyStageCode.Boarding, "Boarding",
            "Boarding party requested. You're physically meeting boats.",
            events => EarliestOf(events, JourneyEventType.ShowingRequested, JourneyEventType.ShowingConfirmed, JourneyEventType.ShowingCompleted)),

        new(JourneyStageCode.SeaTrial, "Sea Trial",
            "Surveys and financing are in play. Deep evaluation mode.",
            events => EarliestOf(events, JourneyEventType.SurveyRequested, JourneyEventType.SurveyScheduled, JourneyEventType.SurveyCompleted, JourneyEventType.FinancingInquirySent)),

        new(JourneyStageCode.MadePort, "Made Port",
            "Voyage complete. You found her.",
            events => EarliestOf(events, JourneyEventType.BrokerReviewPosted)),
    };

    public (List<JourneyStage> Stages, JourneyStageCode Current) Calculate(IReadOnlyList<JourneyEvent> events)
    {
        // Pass 1: evaluate each stage rule independently against the raw event stream.
        var raw = Rules.Select(r => r.EnteredAt(events)).ToList();

        // Pass 2: find the highest-index stage that fired independently. If any
        // higher stage fired, every stage beneath it is conceptually "passed
        // through" even if its own rule happened not to match (e.g. user
        // favorited a boat before ever performing a search — Shortlisting fires
        // but LeftHarbor didn't, yet they clearly are past LeftHarbor).
        var highestReached = -1;
        for (var i = raw.Count - 1; i >= 0; i--)
        {
            if (raw[i].HasValue)
            {
                highestReached = i;
                break;
            }
        }

        // Pass 3: back-fill any un-fired lower stage with the earliest event
        // timestamp, so the visible stage ladder is monotonic and matches the
        // user's actual position.
        DateTime? earliestEvent = events.Count > 0 ? events.Min(e => e.Timestamp) : null;
        if (highestReached >= 0 && earliestEvent.HasValue)
        {
            for (var i = 0; i <= highestReached; i++)
            {
                if (!raw[i].HasValue)
                {
                    raw[i] = earliestEvent;
                }
            }
        }

        // Pass 4: enforce monotonically non-decreasing entry timestamps. A
        // later stage must never be "entered" before an earlier stage.
        DateTime? prev = null;
        for (var i = 0; i < raw.Count; i++)
        {
            if (raw[i].HasValue)
            {
                if (prev.HasValue && raw[i] < prev)
                {
                    raw[i] = prev;
                }
                prev = raw[i];
            }
        }

        // Pass 5: materialize the stage ladder and pick the current stage.
        var results = new List<JourneyStage>(Rules.Length);
        var current = JourneyStageCode.Dreaming;

        for (var i = 0; i < Rules.Length; i++)
        {
            var rule = Rules[i];
            var enteredAt = raw[i];
            var reached = enteredAt.HasValue;
            if (reached)
            {
                current = rule.Code;
            }

            results.Add(new JourneyStage
            {
                Code = rule.Code,
                Name = rule.Name,
                Description = rule.Description,
                IsReached = reached,
                IsActive = false, // set below
                EnteredAt = enteredAt,
                ProgressWithin = 0,
            });
        }

        // Mark the highest reached stage as active.
        for (var i = results.Count - 1; i >= 0; i--)
        {
            if (results[i].IsReached)
            {
                results[i].IsActive = true;
                break;
            }
        }

        // If literally nothing has happened, Dreaming is the active stage.
        if (!results.Any(r => r.IsActive) && results.Count > 0)
        {
            results[0].IsActive = true;
            results[0].IsReached = true;
            current = JourneyStageCode.Dreaming;
        }

        return (results, current);
    }

    /// <summary>
    /// Compute progress toward the next stage beyond <paramref name="current"/>.
    /// Returns null when the user has already reached <see cref="JourneyStageCode.MadePort"/>.
    /// Every gate is evaluated against the full event history so the counter
    /// reflects the user's current standing, not just new-since-last-check.
    /// </summary>
    public JourneyStageGateProgress? ComputeNextGate(
        JourneyStageCode current,
        IReadOnlyList<JourneyEvent> events)
    {
        return current switch
        {
            JourneyStageCode.Dreaming => Gate(
                JourneyStageCode.Dreaming,
                JourneyStageCode.LeftHarbor,
                "Left Harbor",
                "Perform your first search",
                CountOf(events, JourneyEventType.SearchPerformed, JourneyEventType.NaturalLanguageSearch, JourneyEventType.AccountCreated),
                1,
                BuildWhy("You've viewed", CountOf(events, JourneyEventType.BoatViewed), "boat", "boats", "while dreaming"),
                "/app/boats",
                "Search boats"),

            JourneyStageCode.LeftHarbor => Gate(
                JourneyStageCode.LeftHarbor,
                JourneyStageCode.Exploring,
                "Exploring",
                "View 5 boats",
                Math.Min(5, DistinctBoatsOf(events, JourneyEventType.BoatViewed)),
                5,
                BuildWhy("You've viewed", DistinctBoatsOf(events, JourneyEventType.BoatViewed), "distinct boat", "distinct boats", "so far"),
                "/app/boats",
                "Browse boats"),

            JourneyStageCode.Exploring => Gate(
                JourneyStageCode.Exploring,
                JourneyStageCode.Shortlisting,
                "Shortlisting",
                "Favorite your first boat",
                Math.Min(1, CountOf(events, JourneyEventType.BoatFavorited)),
                1,
                BuildWhy("You've scouted", DistinctBoatsOf(events, JourneyEventType.BoatViewed), "boat", "boats", null),
                "/app/boats",
                "Find a favorite"),

            JourneyStageCode.Shortlisting => GateCombo(
                JourneyStageCode.Shortlisting,
                JourneyStageCode.Narrowing,
                "Narrowing",
                "Save a search and set a price alert",
                hasSearch: CountOf(events, JourneyEventType.SearchSaved) > 0,
                hasAlert: CountOf(events, JourneyEventType.PriceAlertCreated, JourneyEventType.SmartAlertCreated) > 0,
                BuildWhy("You have", CountOf(events, JourneyEventType.BoatFavorited), "favorite", "favorites", "anchored"),
                "/app/boats",
                "Save a search"),

            JourneyStageCode.Narrowing => Gate(
                JourneyStageCode.Narrowing,
                JourneyStageCode.Hailing,
                "Hailing",
                "Contact a broker or mark a boat Pursuing",
                Math.Min(1, CountOf(events, JourneyEventType.BrokerInquirySent) + CountOfPursuing(events)),
                1,
                BuildWhy("You're tracking", CountOf(events, JourneyEventType.BoatFavorited), "favorite", "favorites", "with alerts"),
                null,
                null),

            JourneyStageCode.Hailing => Gate(
                JourneyStageCode.Hailing,
                JourneyStageCode.Boarding,
                "Boarding",
                "Schedule a showing",
                Math.Min(1, CountOf(events, JourneyEventType.ShowingRequested, JourneyEventType.ShowingConfirmed, JourneyEventType.ShowingCompleted)),
                1,
                BuildWhy("You've hailed brokers on", DistinctBoatsOf(events, JourneyEventType.BrokerInquirySent), "boat", "boats", null),
                null,
                null),

            JourneyStageCode.Boarding => Gate(
                JourneyStageCode.Boarding,
                JourneyStageCode.SeaTrial,
                "Sea Trial",
                "Request a survey or explore financing",
                Math.Min(1, CountOf(events, JourneyEventType.SurveyRequested, JourneyEventType.SurveyScheduled, JourneyEventType.SurveyCompleted, JourneyEventType.FinancingInquirySent)),
                1,
                BuildWhy("You've toured", DistinctBoatsOf(events, JourneyEventType.ShowingRequested, JourneyEventType.ShowingConfirmed, JourneyEventType.ShowingCompleted), "boat", "boats", null),
                null,
                null),

            JourneyStageCode.SeaTrial => Gate(
                JourneyStageCode.SeaTrial,
                JourneyStageCode.MadePort,
                "Made Port",
                "Post a broker review when you close",
                Math.Min(1, CountOf(events, JourneyEventType.BrokerReviewPosted)),
                1,
                BuildWhy("You're running", CountOf(events, JourneyEventType.SurveyRequested, JourneyEventType.SurveyScheduled, JourneyEventType.SurveyCompleted), "survey", "surveys", "on the books"),
                null,
                null),

            // MadePort is terminal.
            _ => null,
        };
    }

    /// <summary>
    /// A single sentence summarizing why the user is currently in the given
    /// stage. Uses the same evidence lookups as <see cref="ComputeNextGate"/>
    /// so the Stage & Next strip reads as a coherent pair.
    /// </summary>
    public string BuildStageWhy(
        JourneyStageCode current,
        IReadOnlyList<JourneyEvent> events)
    {
        return current switch
        {
            JourneyStageCode.Dreaming =>
                "You've started browsing. Keep looking — your voyage begins the moment you search.",
            JourneyStageCode.LeftHarbor =>
                $"Because you've viewed {DistinctBoatsOf(events, JourneyEventType.BoatViewed)} boat(s) since casting off.".Replace("boat(s)", Plural(DistinctBoatsOf(events, JourneyEventType.BoatViewed), "boat")),
            JourneyStageCode.Exploring =>
                $"Because you've scanned {DistinctBoatsOf(events, JourneyEventType.BoatViewed)} {Plural(DistinctBoatsOf(events, JourneyEventType.BoatViewed), "boat")} — enough to see patterns.",
            JourneyStageCode.Shortlisting =>
                $"Because you've anchored {CountOf(events, JourneyEventType.BoatFavorited)} {Plural(CountOf(events, JourneyEventType.BoatFavorited), "favorite")}.",
            JourneyStageCode.Narrowing =>
                $"Because you've saved searches and set alerts — your standing orders are in place.",
            JourneyStageCode.Hailing =>
                $"Because you've contacted brokers or flagged {CountOfPursuing(events)} {Plural(CountOfPursuing(events), "boat")} as Pursuing.",
            JourneyStageCode.Boarding =>
                $"Because you've stepped aboard. {CountOf(events, JourneyEventType.ShowingRequested, JourneyEventType.ShowingConfirmed, JourneyEventType.ShowingCompleted)} showing(s) logged."
                    .Replace("showing(s)", Plural(CountOf(events, JourneyEventType.ShowingRequested, JourneyEventType.ShowingConfirmed, JourneyEventType.ShowingCompleted), "showing")),
            JourneyStageCode.SeaTrial =>
                $"Because you've moved to deep evaluation — surveys and financing are in play.",
            JourneyStageCode.MadePort =>
                "You found her. Voyage complete.",
            _ => string.Empty,
        };
    }

    // ---- helpers ----

    private static JourneyStageGateProgress Gate(
        JourneyStageCode from,
        JourneyStageCode to,
        string toName,
        string label,
        int current,
        int target,
        string? why,
        string? actionUrl,
        string? actionLabel) => new()
    {
        FromStage = from,
        ToStage = to,
        ToStageName = toName,
        GateLabel = label,
        Current = Math.Min(current, target),
        Target = target,
        WhyCurrent = why,
        ActionUrl = actionUrl,
        ActionLabel = actionLabel,
    };

    private static JourneyStageGateProgress GateCombo(
        JourneyStageCode from,
        JourneyStageCode to,
        string toName,
        string label,
        bool hasSearch,
        bool hasAlert,
        string? why,
        string? actionUrl,
        string? actionLabel)
    {
        var current = (hasSearch ? 1 : 0) + (hasAlert ? 1 : 0);
        return new JourneyStageGateProgress
        {
            FromStage = from,
            ToStage = to,
            ToStageName = toName,
            GateLabel = label,
            Current = current,
            Target = 2,
            WhyCurrent = why,
            ActionUrl = actionUrl,
            ActionLabel = actionLabel,
        };
    }

    private static int CountOf(IReadOnlyList<JourneyEvent> events, params JourneyEventType[] types)
    {
        var n = 0;
        foreach (var e in events)
        {
            if (Array.IndexOf(types, e.Type) >= 0) n++;
        }
        return n;
    }

    private static int DistinctBoatsOf(IReadOnlyList<JourneyEvent> events, params JourneyEventType[] types)
    {
        var ids = new HashSet<int>();
        foreach (var e in events)
        {
            if (Array.IndexOf(types, e.Type) < 0) continue;
            if (e.Boat?.BoatListingId is int id) ids.Add(id);
        }
        return ids.Count;
    }

    private static int CountOfPursuing(IReadOnlyList<JourneyEvent> events)
    {
        var n = 0;
        foreach (var e in events)
        {
            if (e.Type != JourneyEventType.InterestStatusChanged) continue;
            if (e.Metadata is not null &&
                e.Metadata.TryGetValue("status", out var v) &&
                v is int s &&
                s == (int)Models.Listings.InterestStatus.Pursuing)
            {
                n++;
            }
        }
        return n;
    }

    private static string? BuildWhy(string prefix, int count, string singular, string plural, string? suffix)
    {
        if (count <= 0) return null;
        var word = count == 1 ? singular : plural;
        return string.IsNullOrEmpty(suffix)
            ? $"{prefix} {count} {word}."
            : $"{prefix} {count} {word} {suffix}.";
    }

    private static string Plural(int count, string singular) =>
        count == 1 ? singular : singular + "s";

    private static DateTime? EarliestOf(IReadOnlyList<JourneyEvent> events, params JourneyEventType[] types)
    {
        DateTime? earliest = null;
        foreach (var e in events)
        {
            if (Array.IndexOf(types, e.Type) < 0) continue;
            if (!earliest.HasValue || e.Timestamp < earliest) earliest = e.Timestamp;
        }
        return earliest;
    }

    private static DateTime? NthOf(IReadOnlyList<JourneyEvent> events, int n, params JourneyEventType[] types)
    {
        var matches = events
            .Where(e => Array.IndexOf(types, e.Type) >= 0)
            .OrderBy(e => e.Timestamp)
            .ToList();
        return matches.Count >= n ? matches[n - 1].Timestamp : null;
    }

    private sealed record StageRule(
        JourneyStageCode Code,
        string Name,
        string Description,
        Func<IReadOnlyList<JourneyEvent>, DateTime?> EnteredAt);
}
