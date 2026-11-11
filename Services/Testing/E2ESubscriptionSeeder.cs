using SailNexus.Models.Subscription;
using SailNexus.Testing.Contracts;
using static SailNexus.Services.Testing.E2ETestFixtureConstants;

namespace SailNexus.Services.Testing;

/// <summary>
/// Order=600. Seeds <see cref="UserSubscription"/> rows for the
/// e2e users so subscription-tier-aware scenarios have something to
/// gate on. The legacy fixture had NO equivalent — subscription
/// scenarios reached into the in-process <c>_factory.Services</c> and
/// drove Stripe mocks ad-hoc, which doesn't survive the move to
/// external-stack mode.
///
/// Stripe IDs are deterministic test stubs (<c>cus_e2e_pro</c> etc.).
/// The backend never calls Stripe in Testing env, so these never
/// round-trip to real Stripe. If a future scenario needs real Stripe
/// behaviour, it should use Stripe's test-mode API key and override
/// these rows.
/// </summary>
public sealed class E2ESubscriptionSeeder : IE2EPartialSeeder
{
    public int Order => 600;

    /// <summary>
    /// Runs for every scenario that seeds users. Plan tier gates real product
    /// surfaces (deal analysis, style similarity, favorite caps), so any
    /// scenario with users needs its subscriptions or the page under test
    /// renders an upsell instead of the feature.
    /// </summary>
    public IReadOnlySet<E2ESeedScenario> Scenarios => E2EIdentitySeeder.UserScenarios;

    private readonly ILogger<E2ESubscriptionSeeder> _logger;

    public E2ESubscriptionSeeder(ILogger<E2ESubscriptionSeeder> logger)
    {
        _logger = logger;
    }

    public async Task SeedAsync(E2ESeedContext ctx, SnapshotBuilder snapshot, CancellationToken ct)
    {
        if (!ctx.TryGetCarry<Dictionary<string, int>>(E2EIdentitySeeder.CarryUserIdMap, out var userIdMap))
        {
            _logger.LogWarning(
                "E2ESubscriptionSeeder: identity user-id map missing; skipping subscriptions for scenario {Scenario}.",
                ctx.Scenario);
            return;
        }

        var now = ctx.Builder.UtcNow;
        var subs = new List<UserSubscription>();

        // The "standard" e2e user is the default persona used by virtually
        // every favorites/saved-search/alert scenario. Seed them on the real
        // "pro" plan (unlimited everything) so default scenarios don't trip
        // the Free-tier (5 favorites) cap. Limit-test scenarios override
        // with the dedicated fixture plan (E2EFixturePlans — S06: entitlement
        // only, never listed or sold).
        var standardPlan = ctx.Scenario == E2ESeedScenario.UserFavoritesLimitTest
            ? (E2EFixturePlans.FavoritesLimit50, "price_test_favorites_limit_50_monthly", 0L)
            : ("pro", "price_pro_monthly", 4900L);

        foreach (var (aspNetUserId, planId, planSlug, amount) in new[]
        {
            (StandardUserId, standardPlan.Item1, standardPlan.Item2, standardPlan.Item3),
            (ProUserId,      "pro",   "price_pro_monthly",   4900L),  // $49/mo
            (BasicUserId,    "basic", "price_basic_monthly",  900L),  // $9/mo
        })
        {
            if (!userIdMap.TryGetValue(aspNetUserId, out var userId)) continue;

            // Key Stripe IDs by AspNetUserId (unique per persona), not by
            // planId. The standard + pro personas both run on the "pro"
            // plan in default scenarios — sharing sub_e2e_pro would collide
            // on IX_UserSubscriptions_StripeSubscriptionId.
            subs.Add(new UserSubscription
            {
                AspNetUserId = aspNetUserId,
                UserId = userId,
                StripeSubscriptionId = $"sub_e2e_{aspNetUserId}",
                StripeCustomerId = $"cus_e2e_{aspNetUserId}",
                StripePriceId = planSlug,
                PlanId = planId,
                Status = "active",
                CurrentPeriodStart = now.AddDays(-3),
                CurrentPeriodEnd = now.AddDays(27),
                CancelAtPeriodEnd = false,
                AmountCents = amount,
            });
        }

        if (subs.Count == 0) return;

        ctx.Db.UserSubscriptions.AddRange(subs);
        await ctx.Db.SaveChangesAsync(ct);

        // Subscription DTOs aren't on the snapshot today (no step
        // file reads them by literal). The Plan field on each
        // E2ESeededUser already carries the tier label the identity
        // seeder set. If a step file wants the Stripe id, Phase G
        // adds an E2ESeededSubscription DTO — small, additive change.
    }
}
