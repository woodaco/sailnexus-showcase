using SailNexus.DTOs.Journey;

namespace SailNexus.Services.Journey;

/// <summary>
/// S22 (FIND-086): the text a public voyage snapshot shows for an event. Collectors write
/// <see cref="JourneyEvent.Title"/>/<see cref="JourneyEvent.Subtitle"/> for the owner's own
/// timeline, and those carry private detail (listing titles, financing estimates, loan terms,
/// search text). The anonymous snapshot never copies them: every title here is a fixed phrase
/// per <see cref="JourneyEventType"/>, the subtitle is at most the neutral
/// "{Year} {Make} {Model}" label built from structured boat fields, and stage / commendation
/// names come from the system catalogues in the summary (looked up by code, not taken from the
/// event text).
/// </summary>
internal static class VoyageSnapshotPublicText
{
    public static (string Title, string? Subtitle) For(
        JourneyEvent evt,
        string? neutralBoatLabel,
        IReadOnlyDictionary<JourneyStageCode, string> stageNames,
        IReadOnlyDictionary<string, string> milestoneNames)
    {
        ArgumentNullException.ThrowIfNull(evt);

        return evt.Type switch
        {
            JourneyEventType.AccountCreated => ("Voyage began", null),
            JourneyEventType.FirstLogin => ("Came aboard", null),

            JourneyEventType.SearchPerformed => ("Searched the fleet", null),
            JourneyEventType.NaturalLanguageSearch => ("Searched the fleet", null),
            JourneyEventType.BoatViewed => ("Sighted a boat", neutralBoatLabel),
            JourneyEventType.BoatViewedRepeat => ("Returned to a boat", neutralBoatLabel),
            JourneyEventType.NewMatchingListing => ("New match sighted", neutralBoatLabel),
            JourneyEventType.RecommendationGenerated => ("Recommendations charted", null),
            JourneyEventType.RecommendationViewed => ("Reviewed a recommendation", neutralBoatLabel),
            JourneyEventType.TravelPlanned => ("Planned a viewing trip", null),
            JourneyEventType.TravelOptimized => ("Optimised a viewing trip", null),

            JourneyEventType.BoatFavorited => ("Dropped anchor on a boat", neutralBoatLabel),
            JourneyEventType.BoatUnfavorited => ("Weighed anchor", neutralBoatLabel),
            JourneyEventType.BoatModelFavorited => ("Favourited a boat model", neutralBoatLabel),
            JourneyEventType.SearchSaved => ("Saved a search", null),
            JourneyEventType.SavedSearchUpdated => ("Updated a saved search", null),
            JourneyEventType.PriceAlertCreated => ("Set a price watch", neutralBoatLabel),
            JourneyEventType.SmartAlertCreated => ("Set a smart alert", null),
            JourneyEventType.PriceAlertTriggered => ("Price watch triggered", neutralBoatLabel),
            JourneyEventType.PriceDropDetected => ("Price drop spotted", neutralBoatLabel),
            JourneyEventType.PriceDropOnWatched => ("Price drop on a watched boat", neutralBoatLabel),
            JourneyEventType.BoatCompared => ("Compared boats", null),
            JourneyEventType.BoatShared => ("Shared a boat", neutralBoatLabel),
            JourneyEventType.RecommendationRejected => ("Passed on a recommendation", null),
            JourneyEventType.InterestStatusChanged => ("Interest updated", neutralBoatLabel),
            JourneyEventType.DreamBoatListingMatched => ("Dream boat sighted", neutralBoatLabel),

            JourneyEventType.BrokerInquirySent => ("Hailed a broker", neutralBoatLabel),
            JourneyEventType.BrokerInquiryForwarded => ("Hail passed to the broker", neutralBoatLabel),

            JourneyEventType.ShowingRequested => ("Requested a showing", neutralBoatLabel),
            JourneyEventType.ShowingConfirmed => ("Showing confirmed", neutralBoatLabel),
            JourneyEventType.ShowingCompleted => ("Stepped aboard", neutralBoatLabel),
            JourneyEventType.ShowingCancelled => ("Showing cancelled", neutralBoatLabel),

            JourneyEventType.FinancingInquirySent => ("Explored financing", neutralBoatLabel),

            JourneyEventType.SurveyRequested => ("Requested a survey", neutralBoatLabel),
            JourneyEventType.SurveyScheduled => ("Survey scheduled", neutralBoatLabel),
            JourneyEventType.SurveyCompleted => ("Survey completed", neutralBoatLabel),

            JourneyEventType.BrokerReviewPosted => ("Reviewed a broker", null),

            JourneyEventType.SubscriptionStarted => ("Joined the crew", null),
            JourneyEventType.SubscriptionUpgraded => ("Upgraded the crew berth", null),
            JourneyEventType.SubscriptionRenewed => ("Renewed the crew berth", null),
            JourneyEventType.PaymentMade => ("Ship's dues paid", null),
            JourneyEventType.NotificationReceived => ("Signal received", null),
            JourneyEventType.NotificationOpened => ("Signal read", null),

            JourneyEventType.MilestoneUnlocked => (
                evt.MilestoneCode is { } code && milestoneNames.TryGetValue(code, out var milestone)
                    ? $"Commendation earned — {milestone}"
                    : "Commendation earned",
                null),
            JourneyEventType.StageAdvanced => (
                evt.StageAtEvent is { } stageCode && stageNames.TryGetValue(stageCode, out var stage)
                    ? $"Course advanced — {stage}"
                    : "Course advanced",
                null),

            JourneyEventType.CodexEntryRead => ("Read an Atlas entry", null),
            JourneyEventType.CodexEntryMastered => ("Mastered an Atlas entry", null),
            JourneyEventType.GlossaryTermLearned => ("Learned a sailing term", null),
            JourneyEventType.InteractiveLabStarted => ("Started a lab", null),
            JourneyEventType.InteractiveLabCompleted => ("Completed a lab", null),
            JourneyEventType.InteractiveLabMastered => ("Mastered a lab", null),
            JourneyEventType.QuizPassed => ("Passed a quiz", null),
            JourneyEventType.QuizPerfectScored => ("Aced a quiz", null),
            JourneyEventType.HistoricalPortDocked => ("Docked at a historic port", null),
            JourneyEventType.FamousVoyageExplored => ("Explored a famous voyage", null),
            JourneyEventType.ChartOfTheWeekCompleted => ("Completed the chart of the week", null),
            JourneyEventType.AtlasRankAdvanced => ("Advanced in Atlas rank", null),

            _ => ("Logbook entry", null),
        };
    }
}
