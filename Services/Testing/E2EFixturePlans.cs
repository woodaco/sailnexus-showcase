using SailNexus.Services.Users;

namespace SailNexus.Services.Testing;

/// <summary>
/// S06 (FIND-104): subscription plans that exist only for test fixtures. They used to sit in
/// <see cref="SubscriptionPlanCatalog.PredefinedPlans"/>, which made them part of the public
/// catalog: listed by <c>/plans</c>, created as real Stripe products at startup, and buyable
/// through checkout by any user (a $0 plan with 50 of everything).
///
/// Here they are entitlement definitions only. <see cref="SubscriptionPlanCatalog.ResolveEntitlementPlan"/>
/// resolves them so a row the E2E seeder writes (<see cref="E2ESubscriptionSeeder"/>, Testing/E2E-gated)
/// gets the limits the scenario needs; nothing lists, sells or syncs them to Stripe.
/// </summary>
internal static class E2EFixturePlans
{
    /// <summary>The favorites-limit-indicator scenario's plan: 50 favorites, alerts and saved searches.</summary>
    public const string FavoritesLimit50 = "test-favorites-limit-50";

    public static readonly IReadOnlyDictionary<string, SubscriptionPlanConfiguration> Plans =
        new Dictionary<string, SubscriptionPlanConfiguration>
        {
            [FavoritesLimit50] = new()
            {
                Id = FavoritesLimit50,
                Name = "Test: 50 Favorites Limit",
                Description = "E2E test plan for limit-indicator scenarios",
                Price = 0m,
                Currency = "USD",
                Interval = "month",
                Features = new[] { "50 saved favorites" },
                MaxFavorites = 50,
                MaxAlerts = 50,
                MaxSavedSearches = 50,
                CanUseAI = false,
                CanUseSMS = false,
                CanExportCSV = false,
                CanExportExcelPdf = false,
                CanCreateScrapers = false,
                CanAccessAPI = false,
                IsPopular = false,
                Purchasable = false,
                SortOrder = 99
            }
        };
}
