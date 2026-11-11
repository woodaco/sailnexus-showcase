namespace SailNexus.DTOs.Journey;

/// <summary>
/// Canonical visual and categorical metadata for every <see cref="JourneyEventType"/>.
/// Kept as a single dictionary so collectors don't duplicate strings and the frontend
/// can mirror the table verbatim in <c>frontend/src/lib/types/journey.ts</c>.
/// </summary>
public static class JourneyEventMetadata
{
    public record Entry(
        JourneyEventCategory Category,
        string Icon,
        string GradientFrom,
        string GradientTo,
        string DefaultTitle);

    private static readonly IReadOnlyDictionary<JourneyEventType, Entry> Map =
        new Dictionary<JourneyEventType, Entry>
        {
            // System
            [JourneyEventType.AccountCreated] = new(JourneyEventCategory.System,
                "Anchor", "ocean-400", "aqua-400", "Set Sail"),
            [JourneyEventType.FirstLogin] = new(JourneyEventCategory.System,
                "Sailboat", "ocean-400", "aqua-400", "Left Harbor"),

            // Sightings
            [JourneyEventType.SearchPerformed] = new(JourneyEventCategory.Sighting,
                "Search", "ocean-400", "aqua-400", "Scanned the Horizon"),
            [JourneyEventType.NaturalLanguageSearch] = new(JourneyEventCategory.Sighting,
                "MessageCircle", "ocean-400", "aqua-400", "Called Out a Sighting"),
            [JourneyEventType.BoatViewed] = new(JourneyEventCategory.Sighting,
                "Eye", "violet-400", "purple-400", "Sighted a Vessel"),
            [JourneyEventType.BoatViewedRepeat] = new(JourneyEventCategory.Interest,
                "RotateCw", "violet-400", "purple-400", "Circled Back"),
            [JourneyEventType.NewMatchingListing] = new(JourneyEventCategory.Sighting,
                "Sparkles", "aqua-400", "cyan-400", "Fresh Sails Spotted"),
            [JourneyEventType.RecommendationGenerated] = new(JourneyEventCategory.System,
                "Compass", "ocean-400", "cyan-400", "Chart Updated"),
            [JourneyEventType.RecommendationViewed] = new(JourneyEventCategory.Sighting,
                "Map", "ocean-400", "cyan-400", "Consulted the Charts"),
            [JourneyEventType.TravelPlanned] = new(JourneyEventCategory.Sighting,
                "Route", "ocean-400", "aqua-400", "Plotted a Course"),
            [JourneyEventType.TravelOptimized] = new(JourneyEventCategory.Sighting,
                "Waypoints", "ocean-400", "aqua-400", "Charted Multi-Stop"),

            // Interest
            [JourneyEventType.BoatFavorited] = new(JourneyEventCategory.Interest,
                "Heart", "rose-400", "pink-400", "Dropped Anchor"),
            [JourneyEventType.BoatUnfavorited] = new(JourneyEventCategory.Interest,
                "HeartOff", "slate-400", "slate-500", "Weighed Anchor"),
            [JourneyEventType.BoatModelFavorited] = new(JourneyEventCategory.Interest,
                "Bookmark", "rose-400", "pink-400", "Studied the Class"),
            [JourneyEventType.SearchSaved] = new(JourneyEventCategory.Interest,
                "BookmarkPlus", "aqua-400", "cyan-400", "Standing Orders Posted"),
            [JourneyEventType.SavedSearchUpdated] = new(JourneyEventCategory.Interest,
                "Edit3", "aqua-400", "cyan-400", "Orders Amended"),
            [JourneyEventType.PriceAlertCreated] = new(JourneyEventCategory.Interest,
                "Bell", "amber-400", "orange-400", "Lookout Posted"),
            [JourneyEventType.SmartAlertCreated] = new(JourneyEventCategory.Interest,
                "Radar", "amber-400", "orange-400", "Smart Watch Set"),
            [JourneyEventType.PriceAlertTriggered] = new(JourneyEventCategory.Interest,
                "BellRing", "amber-400", "orange-400", "Watchkeeper Signals"),
            [JourneyEventType.PriceDropDetected] = new(JourneyEventCategory.Interest,
                "TrendingDown", "emerald-400", "teal-400", "Price on the Wind"),
            [JourneyEventType.PriceDropOnWatched] = new(JourneyEventCategory.Interest,
                "TrendingDown", "emerald-400", "teal-400", "Price Dropped on a Watched Vessel"),
            [JourneyEventType.BoatCompared] = new(JourneyEventCategory.Interest,
                "GitCompare", "violet-400", "indigo-400", "Weighed the Options"),
            [JourneyEventType.BoatShared] = new(JourneyEventCategory.Interest,
                "Share2", "violet-400", "indigo-400", "Sent Word"),
            [JourneyEventType.RecommendationRejected] = new(JourneyEventCategory.Interest,
                "XCircle", "slate-400", "slate-500", "Dismissed a Suggestion"),
            [JourneyEventType.InterestStatusChanged] = new(JourneyEventCategory.Interest,
                "TargetArrow", "rose-400", "orange-400", "Interest Updated"),
            [JourneyEventType.DreamBoatListingMatched] = new(JourneyEventCategory.Interest,
                "Sparkles", "amber-400", "yellow-400", "Dream Boat Sighted"),

            // Hails
            [JourneyEventType.BrokerInquirySent] = new(JourneyEventCategory.Hail,
                "Send", "orange-400", "red-400", "Hailed the Broker"),
            [JourneyEventType.BrokerInquiryForwarded] = new(JourneyEventCategory.Hail,
                "MailCheck", "emerald-400", "teal-400", "Message Received"),

            // Boarding
            [JourneyEventType.ShowingRequested] = new(JourneyEventCategory.Boarding,
                "CalendarClock", "emerald-400", "teal-400", "Boarding Party Requested"),
            [JourneyEventType.ShowingConfirmed] = new(JourneyEventCategory.Boarding,
                "CalendarCheck", "emerald-400", "teal-400", "Boarding Confirmed"),
            [JourneyEventType.ShowingCompleted] = new(JourneyEventCategory.Boarding,
                "Footprints", "emerald-400", "teal-400", "Stepped Aboard"),
            [JourneyEventType.ShowingCancelled] = new(JourneyEventCategory.Boarding,
                "CalendarX", "slate-400", "slate-500", "Party Stood Down"),

            // Provisioning
            [JourneyEventType.FinancingInquirySent] = new(JourneyEventCategory.Provisioning,
                "Banknote", "violet-400", "purple-400", "Provisioning Requested"),

            // Sea trial
            [JourneyEventType.SurveyRequested] = new(JourneyEventCategory.SeaTrial,
                "ClipboardCheck", "teal-400", "cyan-400", "Sea Trial Requested"),
            [JourneyEventType.SurveyScheduled] = new(JourneyEventCategory.SeaTrial,
                "CalendarDays", "teal-400", "cyan-400", "Sea Trial on the Books"),
            [JourneyEventType.SurveyCompleted] = new(JourneyEventCategory.SeaTrial,
                "ClipboardList", "teal-400", "cyan-400", "Sea Trial Complete"),

            // Commitment
            [JourneyEventType.BrokerReviewPosted] = new(JourneyEventCategory.Commitment,
                "Star", "amber-400", "yellow-400", "Logged a Review"),

            // System / billing
            [JourneyEventType.SubscriptionStarted] = new(JourneyEventCategory.System,
                "Crown", "amber-400", "orange-400", "Upgraded the Rigging"),
            [JourneyEventType.SubscriptionUpgraded] = new(JourneyEventCategory.System,
                "ArrowUpRight", "amber-400", "orange-400", "Rigging Upgraded"),
            [JourneyEventType.SubscriptionRenewed] = new(JourneyEventCategory.System,
                "RefreshCw", "amber-400", "orange-400", "Supplies Replenished"),
            [JourneyEventType.PaymentMade] = new(JourneyEventCategory.System,
                "Wallet", "emerald-400", "teal-400", "Ship's Chest Opened"),
            [JourneyEventType.NotificationReceived] = new(JourneyEventCategory.System,
                "Mail", "slate-400", "slate-500", "Semaphore Signal"),
            [JourneyEventType.NotificationOpened] = new(JourneyEventCategory.System,
                "MailOpen", "slate-400", "slate-500", "Signal Read"),

            // Derived
            [JourneyEventType.MilestoneUnlocked] = new(JourneyEventCategory.Commendation,
                "Award", "amber-400", "yellow-400", "Commendation Earned"),
            [JourneyEventType.StageAdvanced] = new(JourneyEventCategory.Commendation,
                "Flag", "ocean-400", "aqua-400", "Course Advanced"),

            // Sailing Atlas — learning / knowledge progression
            [JourneyEventType.CodexEntryRead] = new(JourneyEventCategory.Study,
                "BookOpen", "ocean-400", "aqua-400", "Chapter Read"),
            [JourneyEventType.CodexEntryMastered] = new(JourneyEventCategory.Study,
                "BookMarked", "sunset-400", "amber-400", "Chapter Mastered"),
            [JourneyEventType.GlossaryTermLearned] = new(JourneyEventCategory.Study,
                "Sparkles", "aqua-400", "cyan-400", "Term Learned"),
            [JourneyEventType.InteractiveLabStarted] = new(JourneyEventCategory.Study,
                "Beaker", "coral-400", "rose-400", "Lab Opened"),
            [JourneyEventType.InteractiveLabCompleted] = new(JourneyEventCategory.Study,
                "CheckCircle2", "coral-400", "sunset-400", "Lab Completed"),
            [JourneyEventType.InteractiveLabMastered] = new(JourneyEventCategory.Study,
                "Star", "sunset-400", "amber-400", "Lab Mastered"),
            [JourneyEventType.QuizPassed] = new(JourneyEventCategory.Study,
                "Award", "ocean-400", "aqua-400", "Quiz Passed"),
            [JourneyEventType.QuizPerfectScored] = new(JourneyEventCategory.Study,
                "Trophy", "sunset-400", "amber-400", "Perfect Quiz"),
            [JourneyEventType.HistoricalPortDocked] = new(JourneyEventCategory.Study,
                "MapPin", "amber-400", "yellow-400", "History Dock"),
            [JourneyEventType.FamousVoyageExplored] = new(JourneyEventCategory.Study,
                "Compass", "amber-400", "orange-400", "Voyage Explored"),
            [JourneyEventType.ChartOfTheWeekCompleted] = new(JourneyEventCategory.Study,
                "ScrollText", "ocean-400", "aqua-400", "Chart of the Week"),
            [JourneyEventType.AtlasRankAdvanced] = new(JourneyEventCategory.Commendation,
                "Crown", "sunset-400", "amber-400", "Rank Advanced"),
        };

    public static Entry For(JourneyEventType type) =>
        Map.TryGetValue(type, out var entry)
            ? entry
            : new Entry(JourneyEventCategory.System, "Circle", "slate-400", "slate-500", type.ToString());

    public static void Apply(JourneyEvent evt)
    {
        var entry = For(evt.Type);
        evt.Category = entry.Category;
        evt.Icon = entry.Icon;
        evt.GradientFrom = entry.GradientFrom;
        evt.GradientTo = entry.GradientTo;
        if (string.IsNullOrEmpty(evt.Title))
        {
            evt.Title = entry.DefaultTitle;
        }
    }
}
