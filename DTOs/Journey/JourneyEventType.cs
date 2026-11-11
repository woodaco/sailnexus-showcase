namespace SailNexus.DTOs.Journey;

/// <summary>
/// Canonical enum for every kind of event that can appear on a user's voyage timeline.
/// Each value maps to one or more source entities via a collector in
/// <see cref="SailNexus.Managers.Concrete.Journey.Collectors"/>.
/// </summary>
public enum JourneyEventType
{
    // System
    AccountCreated = 0,
    FirstLogin = 1,

    // Sightings (exploration)
    SearchPerformed = 10,
    NaturalLanguageSearch = 11,
    BoatViewed = 12,
    BoatViewedRepeat = 13,
    NewMatchingListing = 14,
    RecommendationGenerated = 15,
    RecommendationViewed = 16,
    TravelPlanned = 17,
    TravelOptimized = 18,

    // Interest
    BoatFavorited = 30,
    BoatUnfavorited = 31,
    BoatModelFavorited = 32,
    SearchSaved = 33,
    SavedSearchUpdated = 34,
    PriceAlertCreated = 35,
    SmartAlertCreated = 36,
    PriceAlertTriggered = 37,
    PriceDropDetected = 38,
    /// <summary>
    /// A price drop occurred on a boat the user is watching (favorited or
    /// has an active <c>BoatWatch</c> price-alert subscription targeting
    /// the listing). Distinct from <see cref="PriceDropDetected"/>, which
    /// is anonymous market-wide. Emitted by <c>PriceDropOnWatchedCollector</c>
    /// over the trailing 30-day window.
    /// </summary>
    PriceDropOnWatched = 44,
    BoatCompared = 39,
    BoatShared = 40,
    RecommendationRejected = 41,
    /// <summary>
    /// A user changed the interest status on a favorited boat (e.g.,
    /// Watching → Pursuing). Iteration 2 addition — drives the active-pursuit
    /// styling on the hero globe and the First Pursuit / Decisive milestones.
    /// </summary>
    InterestStatusChanged = 42,
    /// <summary>
    /// A new listing was aggregated that matches a user's Dream Boat model.
    /// Iteration 2 addition — fires the dream-boat-found milestone the first
    /// time and surfaces as a highlighted card in the Logbook.
    /// </summary>
    DreamBoatListingMatched = 43,

    // Hails (broker contact)
    BrokerInquirySent = 60,
    BrokerInquiryForwarded = 61,

    // Boarding (showings)
    ShowingRequested = 70,
    ShowingConfirmed = 71,
    ShowingCompleted = 72,
    ShowingCancelled = 73,

    // Provisioning (financing)
    FinancingInquirySent = 80,

    // Sea trials (surveys)
    SurveyRequested = 90,
    SurveyScheduled = 91,
    SurveyCompleted = 92,

    // Commitment
    BrokerReviewPosted = 100,

    // System/billing
    SubscriptionStarted = 110,
    SubscriptionUpgraded = 111,
    SubscriptionRenewed = 112,
    PaymentMade = 113,
    NotificationReceived = 114,
    NotificationOpened = 115,

    // Derived commendation/stage markers
    MilestoneUnlocked = 200,
    StageAdvanced = 201,

    // ── Sailing Atlas (learning / knowledge progression) ──────────────
    // Event codes in the 300 block. Added by plan mossy-twirling-frog
    // Phase 3 — the Atlas and the Voyage share one timeline.
    CodexEntryRead = 300,
    CodexEntryMastered = 301,
    GlossaryTermLearned = 302,

    InteractiveLabStarted = 310,
    InteractiveLabCompleted = 311,
    InteractiveLabMastered = 312,

    QuizPassed = 320,
    QuizPerfectScored = 321,

    HistoricalPortDocked = 330,
    FamousVoyageExplored = 331,

    ChartOfTheWeekCompleted = 340,

    /// <summary>
    /// The user crossed into a new atlas rank band (Deckhand → Able
    /// Seaman → Bosun → Mate → Skipper → Captain → Master Mariner).
    /// Emitted by the AtlasRankCollector.
    /// </summary>
    AtlasRankAdvanced = 350,
}
