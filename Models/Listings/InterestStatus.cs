namespace SailNexus.Models.Listings;

/// <summary>
/// User-declared buying intent for a favorited boat listing. Default is
/// <see cref="Watching"/> — simple favoriting without commitment. The user
/// can upgrade to <see cref="Pursuing"/> explicitly (or the system bumps
/// them up automatically when they take committing actions like sending a
/// broker inquiry or requesting a showing).
///
/// Nuance within <see cref="Pursuing"/> (showing scheduled, survey in
/// progress, negotiation active) is NOT modeled as separate enum values.
/// Those facts are derived from the underlying events (ShowingRequested,
/// SurveyRequested, BrokerInquirySent) and surfaced as sub-badges under
/// the Pursuing pill in the UI. Keeps the state machine small.
///
/// See CLAUDE.md iteration 2 plan, Part 3, for the full rationale.
/// </summary>
public enum InterestStatus
{
    /// <summary>Casually tracking. Default when a boat is first favorited.</summary>
    Watching = 0,

    /// <summary>Actively interested. Promoted automatically on first broker inquiry or showing request.</summary>
    Pursuing = 1,

    /// <summary>Ruled out. Archived but retrievable.</summary>
    Passed = 2,

    /// <summary>
    /// Aspirational. Usually applies to a boat MODEL via
    /// <see cref="UserFavoriteBoat"/>, but also usable on a specific listing
    /// the user is dreaming about without committing to pursue.
    /// </summary>
    Dream = 3
}
