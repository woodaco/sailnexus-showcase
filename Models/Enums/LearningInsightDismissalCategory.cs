namespace SailNexus.Models.Enums;

/// <summary>
/// Reason an admin gave when dismissing a recommendation or insight from
/// the admin board. Drives the "Why dismiss?" modal and is later useful
/// for analytics on which kinds of signals are usually irrelevant.
/// </summary>
public enum LearningInsightDismissalCategory
{
    /// <summary>Default — no specific category chosen.</summary>
    Unspecified = 0,

    /// <summary>Signal is true and useful but admin already knows + has it under control.</summary>
    StillRelevant = 1,

    /// <summary>Signal doesn't apply to this environment / scraper config.</summary>
    NotApplicable = 2,

    /// <summary>Already handled by a different change/PR/incident.</summary>
    AlreadyHandled = 3,

    /// <summary>Signal is too weak to act on; need more applications/feedback first.</summary>
    NeedMoreData = 4,

    /// <summary>Catch-all — free-text notes carry the detail.</summary>
    Other = 5,
}
