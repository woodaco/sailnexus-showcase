namespace SailNexus.Constants;

/// <summary>
/// Strongly-typed identifiers for active feature flags. Currently empty —
/// the five rollout flags from the alert pipeline + enrichment + watched-boat
/// rescrape rounds were removed once those features shipped (per the
/// "delete the flag when the feature is done" rule).
///
/// Add a new flag by adding an enum member here and a matching definition
/// in <see cref="FeatureFlagRegistry"/>. The persistence layer
/// (<c>FeatureFlagStates</c> table, admin UI, audit log, hosted seeder)
/// stays in place for the next rollout.
/// </summary>
public enum FeatureFlagKey
{
}
