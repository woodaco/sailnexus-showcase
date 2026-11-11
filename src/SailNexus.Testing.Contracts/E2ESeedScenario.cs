namespace SailNexus.Testing.Contracts;

/// <summary>
/// Named seed profiles that <c>IE2ETestDataSeeder</c> implementations
/// can produce. (The interface lives in the production project and
/// can't be cref'd from this assembly without a cyclic reference.)
/// Feature files declare the scenario they need via the
/// Gherkin tag <c>@e2e-fixture(ScenarioName)</c>; <see cref="Default"/> is
/// the implicit fallback when no tag is present.
///
/// New scenarios are added here, then implemented as a class under
/// <c>Services/Testing/Scenarios/</c> in the production project. The enum
/// is the public contract; the scenario class is the implementation.
/// </summary>
public enum E2ESeedScenario
{
    /// <summary>
    /// The full historical seed set — 6 e2e users, ~50 boats, alerts,
    /// favorites, saved searches, scraper configs + runs + activity logs.
    /// Mirrors what <c>SeedTestDataAsync</c> produced before the refactor.
    /// </summary>
    Default = 0,

    /// <summary>
    /// Identity users only, no boats / alerts / scraper data. Fastest
    /// reset; for auth-only scenarios that don't care about content.
    /// </summary>
    BasicUsersOnly = 1,

    /// <summary>
    /// Identity users + a deliberately diverse boat catalog tuned for
    /// exercising the search / filter UI (multiple makes, lengths, price
    /// bands, locations). No alerts or scraper data.
    /// </summary>
    SearchTesting = 2,

    /// <summary>
    /// Identity + boats + scraper configurations + completed runs +
    /// activity logs, suitable for the admin analytics views.
    /// </summary>
    AdminAnalytics = 3,

    /// <summary>
    /// Identity users with subscription plans wired (basic / pro / admin
    /// tiers + Stripe customer ids stubbed). Plus 1-2 boats so paid-tier
    /// gates have something to gate on.
    /// </summary>
    Subscription = 4,

    /// <summary>
    /// Identity + boats + at least one <c>BoatEnrichmentJob</c> in
    /// <c>AwaitingModeration</c> state pointing at a known boat, for the
    /// moderation flow.
    /// </summary>
    EnrichmentModeration = 5,

    /// <summary>
    /// Empty database + a single admin user. The smoke / page-health
    /// fixture; pages must render with no content.
    /// </summary>
    PageHealth = 6,

    /// <summary>
    /// Truly empty — no identity users, no application rows. Reserved
    /// for tests that exercise the bootstrap / first-boot flow itself.
    /// </summary>
    Empty = 7,

    /// <summary>
    /// Identity + a boat catalog tuned for the boat detail / comparison
    /// audit feature: ≥5 boats, each with multiple <c>ListingImage</c>
    /// rows so the gallery and similar-boats sections have content.
    /// </summary>
    BoatAudit = 8,

    /// <summary>
    /// Identity + ≥3 scraper configurations with mixed health states
    /// (Healthy / Warning / Unhealthy) plus runs and activity logs so
    /// the admin scrapers page renders rows.
    /// </summary>
    ScraperManagement = 9,

    /// <summary>
    /// Identity + boats with deliberately varied <c>DealScore</c> values
    /// covering low / mid / high bands so the deal-finder page renders
    /// score badges in every color tier.
    /// </summary>
    Deals = 10,

    /// <summary>
    /// Identity + the standard boat catalog so the journey timeline has
    /// boats to surface. Journey events themselves are seeded via the
    /// dedicated test-fixture HTTP endpoint, not this scenario.
    /// </summary>
    Journey = 11,

    /// <summary>
    /// Identity + atlas pillar content + glossary terms for the atlas
    /// content feature. Atlas rows are seeded via the test-fixture HTTP
    /// endpoint; this scenario ensures auth + nav users exist.
    /// </summary>
    AtlasContent = 12,

    /// <summary>
    /// Identity + boat catalog + the standard test user assigned the
    /// <c>test-favorites-limit-50</c> subscription plan and pre-seeded
    /// up to 50 <c>UserFavorite</c> rows. Drives the favorites-limit
    /// indicator scenarios that need a real <c>MaxFavorites=50</c> on
    /// the active subscription.
    /// </summary>
    UserFavoritesLimitTest = 13,
}
