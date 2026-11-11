using SailNexus.DTOs.Journey;

namespace SailNexus.Managers.Concrete.Journey;

/// <summary>
/// Derives the commendation catalog (earned + locked) from a collected event list.
/// Every milestone is deterministic: given the same events, the same milestones
/// unlock with the same triggering event ids. No persistence required.
/// </summary>
public class JourneyMilestoneCalculator
{
    private static readonly MilestoneRule[] Rules =
    {
        // ── Sightings ──────────────────────────────────────────────
        Count("first_sighting", "First Sighting", "Viewed your first vessel",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.BoatViewed),
        CountDistinctBoat("deep_scout", "Deep Scout", "Viewed 10 different vessels",
            JourneyMilestoneRarity.Common, 10, JourneyEventType.BoatViewed),
        CountDistinctBoat("harbor_master", "Harbor Master", "Viewed 100 different vessels",
            JourneyMilestoneRarity.Uncommon, 100, JourneyEventType.BoatViewed),
        CountDistinctBoat("armada_admirer", "Armada Admirer", "Viewed 500 different vessels",
            JourneyMilestoneRarity.Rare, 500, JourneyEventType.BoatViewed),

        // ── Interest ───────────────────────────────────────────────
        Count("anchored_interest", "Anchored Interest", "First favorite dropped",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.BoatFavorited),
        Count("fleet_curator", "Fleet Curator", "10 boats favorited",
            JourneyMilestoneRarity.Common, 10, JourneyEventType.BoatFavorited),
        Count("collectors_eye", "Collector's Eye", "25 boats favorited",
            JourneyMilestoneRarity.Uncommon, 25, JourneyEventType.BoatFavorited),
        Count("class_scholar", "Class Scholar", "5 boat classes favorited",
            JourneyMilestoneRarity.Common, 5, JourneyEventType.BoatModelFavorited),

        // ── Narrowing ──────────────────────────────────────────────
        Count("standing_orders", "Standing Orders", "First saved search",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.SearchSaved),
        Count("fleet_scout", "Fleet Scout", "5 saved searches",
            JourneyMilestoneRarity.Uncommon, 5, JourneyEventType.SearchSaved),
        Count("watchkeeper", "Watchkeeper", "First price alert posted",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.PriceAlertCreated, JourneyEventType.SmartAlertCreated),
        Count("smart_captain", "Smart Captain", "First smart alert",
            JourneyMilestoneRarity.Uncommon, 1, JourneyEventType.SmartAlertCreated),

        // ── Hails ──────────────────────────────────────────────────
        Count("first_hail", "First Hail", "Contacted a broker",
            JourneyMilestoneRarity.Uncommon, 1, JourneyEventType.BrokerInquirySent),
        Count("broker_whisperer", "Broker Whisperer", "5 broker hails sent",
            JourneyMilestoneRarity.Rare, 5, JourneyEventType.BrokerInquirySent),

        // ── Interest status (iteration 2) ─────────────────────────
        CountInterestStatus("first_pursuit", "First Pursuit",
            "Marked your first boat as Pursuing",
            JourneyMilestoneRarity.Common, 1, Models.Listings.InterestStatus.Pursuing),
        CountInterestStatusSimultaneous("serious_shortlist", "Serious Shortlist",
            "3 boats in active pursuit at once",
            JourneyMilestoneRarity.Rare, 3),
        CountInterestStatus("decisive", "Decisive",
            "Ruled out 5 boats — refining your criteria",
            JourneyMilestoneRarity.Uncommon, 5, Models.Listings.InterestStatus.Passed),
        Count("dream_boat_found", "Dream Boat Sighted",
            "A new listing matched your dream list",
            JourneyMilestoneRarity.Epic, 1, JourneyEventType.DreamBoatListingMatched),

        // ── Boarding ───────────────────────────────────────────────
        Count("boarding_party", "Boarding Party", "First showing requested",
            JourneyMilestoneRarity.Rare, 1, JourneyEventType.ShowingRequested),
        Count("stepped_aboard", "Stepped Aboard", "Completed a showing",
            JourneyMilestoneRarity.Rare, 1, JourneyEventType.ShowingCompleted),

        // ── Sea trial ──────────────────────────────────────────────
        Count("sea_trial", "Sea Trial", "First survey requested",
            JourneyMilestoneRarity.Epic, 1, JourneyEventType.SurveyRequested),
        Count("survey_complete", "Survey Complete", "Completed a marine survey",
            JourneyMilestoneRarity.Epic, 1, JourneyEventType.SurveyCompleted),
        Count("provisioned", "Provisioned", "First financing inquiry",
            JourneyMilestoneRarity.Epic, 1, JourneyEventType.FinancingInquirySent),

        // ── Commitment ─────────────────────────────────────────────
        Count("made_port", "Made Port", "Posted a broker review — voyage complete",
            JourneyMilestoneRarity.Legendary, 1, JourneyEventType.BrokerReviewPosted),

        // ── Distance / geography ───────────────────────────────────
        CountDistinctCountries("ocean_crossing", "Ocean Crossing",
            "Favorited boats in 3 distinct countries",
            JourneyMilestoneRarity.Rare, 3),

        // ── Sailing Atlas — learning progression ───────────────────
        // Knowledge milestones computed from atlas collectors. Added
        // by plan mossy-twirling-frog Phase 3.
        Count("first_chapter", "First Chapter", "Read your first codex entry",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.CodexEntryRead),
        Count("well_read", "Well-Read", "10 codex entries read",
            JourneyMilestoneRarity.Common, 10, JourneyEventType.CodexEntryRead),
        Count("quarter_century", "Quarter Century", "25 codex entries read",
            JourneyMilestoneRarity.Uncommon, 25, JourneyEventType.CodexEntryRead),
        Count("century_scholar", "Century Scholar", "100 codex entries read",
            JourneyMilestoneRarity.Rare, 100, JourneyEventType.CodexEntryRead),
        Count("first_mastery", "First Mastery",
            "Mastered your first chapter with a quiz pass",
            JourneyMilestoneRarity.Uncommon, 1, JourneyEventType.CodexEntryMastered),
        Count("ten_masteries", "Ten Masteries", "10 chapters mastered",
            JourneyMilestoneRarity.Rare, 10, JourneyEventType.CodexEntryMastered),
        Count("perfect_score", "Perfect Score",
            "Scored 100% on an atlas quiz",
            JourneyMilestoneRarity.Rare, 1, JourneyEventType.QuizPerfectScored),
        Count("knot_apprentice", "Knot Apprentice",
            "Completed your first interactive lab",
            JourneyMilestoneRarity.Common, 1, JourneyEventType.InteractiveLabCompleted),
        Count("lab_rat", "Lab Rat", "Completed 5 interactive labs",
            JourneyMilestoneRarity.Uncommon, 5, JourneyEventType.InteractiveLabCompleted),
        Count("term_scholar", "Term Scholar",
            "Learned 25 glossary terms",
            JourneyMilestoneRarity.Uncommon, 25, JourneyEventType.GlossaryTermLearned),
        CountDistinctPillars("polymath", "Polymath",
            "Read at least one chapter from all 15 pillars",
            JourneyMilestoneRarity.Legendary, 15),
        Count("time_traveler", "Time Traveler",
            "Docked at a historical port in the History Atlas",
            JourneyMilestoneRarity.Uncommon, 1, JourneyEventType.HistoricalPortDocked),
        Count("rank_advanced", "Rank Earned",
            "Advanced to a new atlas rank",
            JourneyMilestoneRarity.Uncommon, 1, JourneyEventType.AtlasRankAdvanced),
    };

    public List<JourneyMilestone> Calculate(IReadOnlyList<JourneyEvent> events)
    {
        var results = new List<JourneyMilestone>(Rules.Length);
        foreach (var rule in Rules)
        {
            var (progress, triggeringEventId, unlockedAt) = rule.Evaluate(events);
            var clampedProgress = Math.Min(progress, rule.Target);
            var isUnlocked = progress >= rule.Target;
            results.Add(new JourneyMilestone
            {
                Code = rule.Code,
                Name = rule.Name,
                Description = rule.Description,
                Rarity = rule.Rarity,
                IsUnlocked = isUnlocked,
                Progress = clampedProgress,
                Target = rule.Target,
                UnlockedAt = isUnlocked ? unlockedAt : null,
                TriggeringEventId = isUnlocked ? triggeringEventId : null,
            });
        }
        return results;
    }

    // ─── Rule builders ───────────────────────────────────────────

    private static MilestoneRule Count(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target, params JourneyEventType[] types) =>
        new(code, name, description, rarity, target, events =>
        {
            var matches = events
                .Where(e => Array.IndexOf(types, e.Type) >= 0)
                .OrderBy(e => e.Timestamp)
                .ToList();
            if (matches.Count == 0) return (0, null, null);
            if (matches.Count < target) return (matches.Count, null, null);
            var trigger = matches[target - 1];
            return (matches.Count, trigger.Id, trigger.Timestamp);
        });

    private static MilestoneRule CountDistinctBoat(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target, params JourneyEventType[] types) =>
        new(code, name, description, rarity, target, events =>
        {
            var distinct = new Dictionary<int, JourneyEvent>();
            foreach (var e in events.OrderBy(e => e.Timestamp))
            {
                if (Array.IndexOf(types, e.Type) < 0) continue;
                var id = e.Boat?.BoatListingId;
                if (id is null) continue;
                distinct.TryAdd(id.Value, e);
            }
            var count = distinct.Count;
            if (count < target) return (count, null, null);
            var triggering = distinct.Values.OrderBy(e => e.Timestamp).ElementAt(target - 1);
            return (count, triggering.Id, triggering.Timestamp);
        });

    private static MilestoneRule CountDistinctCountries(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target) =>
        new(code, name, description, rarity, target, events =>
        {
            var distinct = new Dictionary<string, JourneyEvent>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in events
                .Where(e => e.Type == JourneyEventType.BoatFavorited)
                .OrderBy(e => e.Timestamp))
            {
                var country = e.Location?.Country;
                if (string.IsNullOrWhiteSpace(country)) continue;
                distinct.TryAdd(country, e);
            }
            var count = distinct.Count;
            if (count < target) return (count, null, null);
            var trigger = distinct.Values.OrderBy(e => e.Timestamp).ElementAt(target - 1);
            return (count, trigger.Id, trigger.Timestamp);
        });

    /// <summary>
    /// Counts the number of DISTINCT pillar slugs touched by atlas-read
    /// events. Unlocks when the target count is reached (e.g., all 15
    /// pillars for the Polymath milestone).
    /// </summary>
    private static MilestoneRule CountDistinctPillars(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target) =>
        new(code, name, description, rarity, target, events =>
        {
            var distinct = new Dictionary<string, JourneyEvent>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in events
                .Where(e => e.Type == JourneyEventType.CodexEntryRead)
                .OrderBy(e => e.Timestamp))
            {
                if (e.Metadata is null) continue;
                if (!e.Metadata.TryGetValue("pillarSlug", out var v) || v is null) continue;
                var slug = v.ToString();
                if (string.IsNullOrWhiteSpace(slug)) continue;
                distinct.TryAdd(slug!, e);
            }
            var count = distinct.Count;
            if (count < target) return (count, null, null);
            var trigger = distinct.Values.OrderBy(e => e.Timestamp).ElementAt(target - 1);
            return (count, trigger.Id, trigger.Timestamp);
        });

    /// <summary>
    /// Counts InterestStatusChanged events where the new status equals the
    /// target value. Triggers when the target-th such change occurs.
    /// </summary>
    private static MilestoneRule CountInterestStatus(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target, Models.Listings.InterestStatus status) =>
        new(code, name, description, rarity, target, events =>
        {
            var matches = events
                .Where(e => e.Type == JourneyEventType.InterestStatusChanged
                    && e.Metadata is not null
                    && e.Metadata.TryGetValue("status", out var v)
                    && v is int s && s == (int)status)
                .OrderBy(e => e.Timestamp)
                .ToList();
            if (matches.Count == 0) return (0, null, null);
            if (matches.Count < target) return (matches.Count, null, null);
            var trigger = matches[target - 1];
            return (matches.Count, trigger.Id, trigger.Timestamp);
        });

    /// <summary>
    /// Counts the maximum number of boats that were SIMULTANEOUSLY in a given
    /// interest state. Unlocks when at least `target` distinct boats were
    /// actively Pursuing at the same time — differs from CountInterestStatus
    /// in that it tracks a peak concurrent count, not a lifetime count.
    /// </summary>
    private static MilestoneRule CountInterestStatusSimultaneous(
        string code, string name, string description,
        JourneyMilestoneRarity rarity, int target) =>
        new(code, name, description, rarity, target, events =>
        {
            // Walk events in chronological order, tracking each boat's current
            // status. At every transition, count how many distinct boats are
            // in Pursuing — record the peak.
            var boatStatus = new Dictionary<int, Models.Listings.InterestStatus>();
            var peak = 0;
            JourneyEvent? triggeringEvent = null;
            foreach (var e in events
                .Where(e => e.Type == JourneyEventType.InterestStatusChanged
                    && e.Boat?.BoatListingId is int
                    && e.Metadata is not null
                    && e.Metadata.TryGetValue("status", out _))
                .OrderBy(e => e.Timestamp))
            {
                var id = e.Boat!.BoatListingId;
                var raw = e.Metadata!.TryGetValue("status", out var v) && v is int iv ? iv : 0;
                boatStatus[id] = (Models.Listings.InterestStatus)raw;
                var concurrent = boatStatus.Values.Count(s => s == Models.Listings.InterestStatus.Pursuing);
                if (concurrent > peak)
                {
                    peak = concurrent;
                    if (peak >= target && triggeringEvent is null)
                        triggeringEvent = e;
                }
            }
            if (peak < target) return (peak, null, null);
            return (peak, triggeringEvent?.Id, triggeringEvent?.Timestamp);
        });

    private sealed record MilestoneRule(
        string Code,
        string Name,
        string Description,
        JourneyMilestoneRarity Rarity,
        int Target,
        Func<IReadOnlyList<JourneyEvent>, (int Progress, string? TriggeringEventId, DateTime? UnlockedAt)> Evaluate);
}
