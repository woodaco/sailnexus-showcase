using FluentAssertions;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Services.Users;

/// <summary>
/// Golden lock over <see cref="SubscriptionPlanCatalog"/> — the single source of truth for
/// what every paying tier is allowed to do. The file's own W3-3 comment records that this
/// table has already drifted out of sync with the enforcement values once (free alerts 3 vs 1,
/// saved searches 1 vs 0) and shipped confusing limits to users, so the numeric limits, the
/// marketing feature strings and the catalog→enforcement projection are all pinned exactly.
///
/// NOTE (documented finding, NOT desired behaviour): <see cref="SubscriptionPlanCatalog.GetPlanFeatures"/>
/// looks the plan up in a case-SENSITIVE dictionary and falls back to "free" on a miss, and
/// SubscriptionEnforcementService.GetLimitsAsync passes the stored <c>Subscription.PlanId</c>
/// straight through with no normalisation. A stored PlanId of "Pro"/"PRO" therefore silently
/// downgrades a paying subscriber to Free limits — no log line, no exception. The current
/// behaviour is pinned below so the downgrade cannot change unnoticed; see
/// <see cref="GetPlanFeatures_PlanIdIsCaseSensitive_WrongCasedPaidPlanSilentlyDowngradesToFree"/>.
/// </summary>
[Trait("Category", "Unit")]
public class SubscriptionPlanCatalogTests
{
    // ---------------------------------------------------------------------
    // PredefinedPlans — key set golden
    // ---------------------------------------------------------------------

    [Fact]
    public void PredefinedPlans_ContainsExactlyTheFourPublicPlanIds()
    {
        // S06 (FIND-104): the internal test plan moved to E2EFixturePlans — the public catalog
        // (what /plans lists and what becomes a Stripe product) is the four real tiers only.
        Assert.Equal(
            new[] { "basic", "enterprise", "free", "pro" },
            SubscriptionPlanCatalog.PredefinedPlans.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void PredefinedPlans_KeyMatchesTheConfigurationIdForEveryPlan()
    {
        foreach (var (key, config) in SubscriptionPlanCatalog.PredefinedPlans)
        {
            Assert.Equal(key, config.Id);
        }
    }

    [Fact]
    public void PredefinedPlans_SortOrderIsUniqueAndPriceIsMonotonicAcrossTheFourPublicTiers()
    {
        var publicTiers = new[] { "free", "basic", "pro", "enterprise" }
            .Select(id => SubscriptionPlanCatalog.PredefinedPlans[id])
            .ToArray();

        Assert.Equal(new[] { 0, 1, 2, 3 }, publicTiers.Select(p => p.SortOrder).ToArray());
        Assert.Equal(new[] { 0m, 9m, 29m, 99m }, publicTiers.Select(p => p.Price).ToArray());
    }

    [Fact]
    public void PredefinedPlans_ExactlyOnePlanIsMarkedPopular_AndItIsPro()
    {
        var popular = SubscriptionPlanCatalog.PredefinedPlans
            .Where(kv => kv.Value.IsPopular)
            .Select(kv => kv.Key)
            .ToArray();

        Assert.Equal(new[] { "pro" }, popular);
    }

    // ---------------------------------------------------------------------
    // PredefinedPlans — per-plan tuple goldens
    // ---------------------------------------------------------------------

    [Fact]
    public void PredefinedPlans_Free_MatchesGoldenTuple()
    {
        var p = SubscriptionPlanCatalog.PredefinedPlans["free"];

        Assert.Equal("free", p.Id);
        Assert.Equal("Free", p.Name);
        Assert.Equal("Browse all listings for free", p.Description);
        Assert.Equal(0m, p.Price);
        Assert.Equal("USD", p.Currency);
        Assert.Equal("month", p.Interval);
        Assert.Equal(5, p.MaxFavorites);
        Assert.Equal(3, p.MaxAlerts);
        Assert.Equal(1, p.MaxSavedSearches);
        Assert.False(p.CanUseAI);
        Assert.False(p.CanUseSMS);
        Assert.False(p.CanExportCSV);
        Assert.False(p.CanExportExcelPdf);
        Assert.False(p.CanCreateScrapers);
        Assert.False(p.CanAccessAPI);
        Assert.False(p.IsPopular);
        Assert.Equal(0, p.SortOrder);
        Assert.Equal(0, p.TrialPeriodDays);
        Assert.Equal(0m, p.SetupFee);
    }

    [Fact]
    public void PredefinedPlans_Basic_MatchesGoldenTuple()
    {
        var p = SubscriptionPlanCatalog.PredefinedPlans["basic"];

        Assert.Equal("basic", p.Id);
        Assert.Equal("Basic", p.Name);
        Assert.Equal("For serious buyers who want organization", p.Description);
        Assert.Equal(9m, p.Price);
        Assert.Equal("USD", p.Currency);
        Assert.Equal("month", p.Interval);
        Assert.Equal(-1, p.MaxFavorites);
        Assert.Equal(10, p.MaxAlerts);
        Assert.Equal(5, p.MaxSavedSearches);
        Assert.False(p.CanUseAI);
        Assert.False(p.CanUseSMS);
        Assert.True(p.CanExportCSV);
        Assert.False(p.CanExportExcelPdf);
        Assert.False(p.CanCreateScrapers);
        Assert.False(p.CanAccessAPI);
        Assert.False(p.IsPopular);
        Assert.Equal(1, p.SortOrder);
    }

    [Fact]
    public void PredefinedPlans_Pro_MatchesGoldenTuple()
    {
        var p = SubscriptionPlanCatalog.PredefinedPlans["pro"];

        Assert.Equal("pro", p.Id);
        Assert.Equal("Pro", p.Name);
        Assert.Equal("AI-powered insights for power users", p.Description);
        Assert.Equal(29m, p.Price);
        Assert.Equal("USD", p.Currency);
        Assert.Equal("month", p.Interval);
        Assert.Equal(-1, p.MaxFavorites);
        Assert.Equal(-1, p.MaxAlerts);
        Assert.Equal(-1, p.MaxSavedSearches);
        Assert.True(p.CanUseAI);
        Assert.True(p.CanUseSMS);
        Assert.True(p.CanExportCSV);
        Assert.True(p.CanExportExcelPdf);
        Assert.False(p.CanCreateScrapers);
        Assert.False(p.CanAccessAPI);
        Assert.True(p.IsPopular);
        Assert.Equal(2, p.SortOrder);
    }

    [Fact]
    public void PredefinedPlans_Enterprise_MatchesGoldenTuple()
    {
        var p = SubscriptionPlanCatalog.PredefinedPlans["enterprise"];

        Assert.Equal("enterprise", p.Id);
        Assert.Equal("Enterprise", p.Name);
        Assert.Equal("For brokers, dealers, and professionals", p.Description);
        Assert.Equal(99m, p.Price);
        Assert.Equal("USD", p.Currency);
        Assert.Equal("month", p.Interval);
        Assert.Equal(-1, p.MaxFavorites);
        Assert.Equal(-1, p.MaxAlerts);
        Assert.Equal(-1, p.MaxSavedSearches);
        Assert.True(p.CanUseAI);
        Assert.True(p.CanUseSMS);
        Assert.True(p.CanExportCSV);
        Assert.True(p.CanExportExcelPdf);
        Assert.True(p.CanCreateScrapers);
        Assert.True(p.CanAccessAPI);
        Assert.False(p.IsPopular);
        Assert.Equal(3, p.SortOrder);
    }

    [Fact]
    public void FixturePlan_TestFavoritesLimit50_MatchesGoldenTuple()
    {
        // The E2E limit-indicator fixture plan (S06: moved out of the public catalog). Pinned
        // so it cannot silently gain a capability (it must stay a Free-equivalent plan with
        // only the caps raised) or become sellable.
        var p = SailNexus.Services.Testing.E2EFixturePlans.Plans["test-favorites-limit-50"];

        Assert.Equal("test-favorites-limit-50", p.Id);
        Assert.Equal("Test: 50 Favorites Limit", p.Name);
        Assert.Equal(0m, p.Price);
        Assert.Equal(50, p.MaxFavorites);
        Assert.Equal(50, p.MaxAlerts);
        Assert.Equal(50, p.MaxSavedSearches);
        Assert.False(p.CanUseAI);
        Assert.False(p.CanUseSMS);
        Assert.False(p.CanExportCSV);
        Assert.False(p.CanExportExcelPdf);
        Assert.False(p.CanCreateScrapers);
        Assert.False(p.CanAccessAPI);
        Assert.False(p.IsPopular);
        Assert.False(p.Purchasable);
        Assert.Equal(99, p.SortOrder);
    }

    // ---------------------------------------------------------------------
    // S06 (FIND-104) — purchasable plans only
    // ---------------------------------------------------------------------

    [Fact]
    public void Purchasable_IsExactlyThePublicPaidTiers()
    {
        Assert.Equal(
            new[] { "basic", "enterprise", "pro" },
            SubscriptionPlanCatalog.PredefinedPlans.Values.Where(p => p.Purchasable)
                .Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
        Assert.All(SubscriptionPlanCatalog.PredefinedPlans.Values.Where(p => p.Purchasable),
            p => Assert.True(p.Price > 0m, $"{p.Id} is purchasable at $0"));
        Assert.All(SailNexus.Services.Testing.E2EFixturePlans.Plans.Values, p => Assert.False(p.Purchasable));
    }

    [Theory]
    [InlineData("basic")]
    [InlineData("pro")]
    [InlineData("enterprise")]
    public void RequirePurchasable_ReturnsThePublicPaidPlan(string planId)
    {
        Assert.Same(SubscriptionPlanCatalog.PredefinedPlans[planId], SubscriptionPlanCatalog.RequirePurchasable(planId));
    }

    [Theory]
    [InlineData("test-favorites-limit-50")]
    [InlineData("free")]
    [InlineData("platinum")]
    [InlineData("Pro")]
    [InlineData("")]
    [InlineData(null)]
    public void RequirePurchasable_RefusesEverythingElse_WithPlanNotPurchasable(string? planId)
    {
        var ex = Assert.Throws<PlanNotPurchasableException>(() => SubscriptionPlanCatalog.RequirePurchasable(planId));
        Assert.Equal("PLAN_NOT_PURCHASABLE", PlanNotPurchasableException.ErrorCode);
        Assert.Equal(planId ?? string.Empty, ex.PlanId);
    }

    [Fact]
    public void StripeBackedPlans_ArePurchasablePlansPlusFree_NeverTheFixturePlan()
    {
        // Free keeps its Stripe product: a plan change downgrades onto its price (S05 review).
        Assert.Equal(
            new[] { "basic", "enterprise", "free", "pro" },
            SubscriptionPlanCatalog.StripeBackedPlans.Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public void ResolveEntitlementPlan_ResolvesTheFixturePlan_SoSeededRowsKeepTheirLimits()
    {
        Assert.Equal(50, SubscriptionPlanCatalog.GetPlanFeatures("test-favorites-limit-50").MaxFavorites);
        Assert.Equal("test-favorites-limit-50", SubscriptionPlanCatalog.GetPlanFeatures("test-favorites-limit-50").PlanId);
        Assert.Same(SubscriptionPlanCatalog.PredefinedPlans["pro"], SubscriptionPlanCatalog.ResolveEntitlementPlan("pro"));
        Assert.Null(SubscriptionPlanCatalog.ResolveEntitlementPlan("platinum"));
        Assert.Null(SubscriptionPlanCatalog.ResolveEntitlementPlan(null));
    }

    [Fact]
    public void PlanIdFromMetadata_DoesNotResolveTheFixturePlan()
    {
        // A Stripe product left over from when the test plan was synced is not a catalog plan.
        Assert.Null(SubscriptionPlanCatalog.PlanIdFromMetadata(
            new Dictionary<string, string> { ["plan_id"] = "test-favorites-limit-50" }));
    }

    // ---------------------------------------------------------------------
    // PredefinedPlans — marketing feature-string goldens
    // ---------------------------------------------------------------------

    [Fact]
    public void PredefinedPlans_Free_FeatureStringsAreExactAndOrdered()
    {
        Assert.Equal(
            new[]
            {
                "Browse ALL listings",
                "Search with all filters",
                "View full boat details",
                "View price history",
                "5 saved favorites",
                "3 price alerts (email)",
                "1 saved search"
            },
            SubscriptionPlanCatalog.PredefinedPlans["free"].Features);
    }

    [Fact]
    public void PredefinedPlans_Basic_FeatureStringsAreExactAndOrdered()
    {
        Assert.Equal(
            new[]
            {
                "Everything in Free",
                "Unlimited favorites",
                "10 price alerts (email)",
                "5 saved searches",
                "CSV export"
            },
            SubscriptionPlanCatalog.PredefinedPlans["basic"].Features);
    }

    [Fact]
    public void PredefinedPlans_Pro_FeatureStringsAreExactAndOrdered()
    {
        Assert.Equal(
            new[]
            {
                "Everything in Basic",
                "AI-powered recommendations",
                "Similar boats finder",
                "Market intelligence & trends",
                "Natural language search",
                "Price predictions",
                "SMS notifications",
                "Unlimited alerts & searches",
                "Excel/PDF export"
            },
            SubscriptionPlanCatalog.PredefinedPlans["pro"].Features);
    }

    [Fact]
    public void PredefinedPlans_Enterprise_FeatureStringsAreExactAndOrdered()
    {
        Assert.Equal(
            new[]
            {
                "Everything in Pro",
                "Custom scrapers",
                "Bulk export",
                "API access",
                "Priority support"
            },
            SubscriptionPlanCatalog.PredefinedPlans["enterprise"].Features);
    }

    [Fact]
    public void PredefinedPlans_FreeMarketingStringsAgreeWithTheNumericLimits()
    {
        // This is the exact drift the W3-3 comment documents: the brochure said one thing
        // and enforcement did another. Tie the two together.
        var free = SubscriptionPlanCatalog.PredefinedPlans["free"];

        Assert.Equal($"{free.MaxFavorites} saved favorites", free.Features[4]);
        Assert.Equal($"{free.MaxAlerts} price alerts (email)", free.Features[5]);
        Assert.Equal($"{free.MaxSavedSearches} saved search", free.Features[6]);
    }

    [Fact]
    public void PredefinedPlans_BasicMarketingStringsAgreeWithTheNumericLimits()
    {
        var basic = SubscriptionPlanCatalog.PredefinedPlans["basic"];

        Assert.Equal($"{basic.MaxAlerts} price alerts (email)", basic.Features[2]);
        Assert.Equal($"{basic.MaxSavedSearches} saved searches", basic.Features[3]);
    }

    // ---------------------------------------------------------------------
    // GetPlanFeatures — catalog/enforcement projection
    // ---------------------------------------------------------------------

    public static TheoryData<string> AllPlanIds()
    {
        var data = new TheoryData<string>();
        foreach (var key in SubscriptionPlanCatalog.PredefinedPlans.Keys)
        {
            data.Add(key);
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(AllPlanIds))]
    public void GetPlanFeatures_ProjectsEveryFieldOfTheConfigurationUnchanged(string planId)
    {
        // The property that would have caught the documented catalog↔enforcement drift:
        // for EVERY known plan the projection is field-for-field equal to the config.
        var config = SubscriptionPlanCatalog.PredefinedPlans[planId];
        var features = SubscriptionPlanCatalog.GetPlanFeatures(planId);

        Assert.Equal(config.MaxFavorites, features.MaxFavorites);
        Assert.Equal(config.MaxAlerts, features.MaxAlerts);
        Assert.Equal(config.MaxSavedSearches, features.MaxSavedSearches);
        Assert.Equal(config.CanUseAI, features.CanUseAI);
        Assert.Equal(config.CanUseSMS, features.CanUseSMS);
        Assert.Equal(config.CanExportCSV, features.CanExportCSV);
        Assert.Equal(config.CanExportExcelPdf, features.CanExportExcelPdf);
        Assert.Equal(config.CanCreateScrapers, features.CanCreateScrapers);
        Assert.Equal(config.CanAccessAPI, features.CanAccessAPI);
        Assert.Equal(config.Id, features.PlanId);
        Assert.Equal(config.Name, features.PlanName);
    }

    [Fact]
    public void GetPlanFeatures_Pro_ReturnsTheAiEnabledUnlimitedTier()
    {
        var f = SubscriptionPlanCatalog.GetPlanFeatures("pro");

        Assert.Equal("pro", f.PlanId);
        Assert.Equal("Pro", f.PlanName);
        Assert.True(f.CanUseAI);
        Assert.True(f.CanUseSMS);
        Assert.True(f.CanExportExcelPdf);
        Assert.False(f.CanCreateScrapers);
        Assert.False(f.CanAccessAPI);
        Assert.Equal(-1, f.MaxAlerts);
        Assert.Equal(-1, f.MaxFavorites);
        Assert.Equal(-1, f.MaxSavedSearches);
    }

    [Fact]
    public void GetPlanFeatures_PlanIdIsCaseSensitive_WrongCasedPaidPlanSilentlyDowngradesToFree()
    {
        // DOCUMENTED BUG (pinned, not endorsed): PredefinedPlans is an ordinal, case-sensitive
        // Dictionary and GetPlanFeatures falls back to "free" on a miss. A stored PlanId that
        // differs only in casing therefore strips a paying subscriber of every paid capability
        // with no log line and no exception. If the lookup is ever made case-insensitive this
        // test SHOULD fail — update it, do not delete it.
        var lower = SubscriptionPlanCatalog.GetPlanFeatures("pro");
        Assert.Equal("pro", lower.PlanId);
        Assert.True(lower.CanUseAI);
        Assert.Equal(-1, lower.MaxAlerts);

        var titleCase = SubscriptionPlanCatalog.GetPlanFeatures("Pro");
        Assert.Equal("free", titleCase.PlanId);
        Assert.Equal("Free", titleCase.PlanName);
        Assert.False(titleCase.CanUseAI);
        Assert.Equal(3, titleCase.MaxAlerts);
        Assert.Equal(5, titleCase.MaxFavorites);
        Assert.Equal(1, titleCase.MaxSavedSearches);

        var upper = SubscriptionPlanCatalog.GetPlanFeatures("PRO");
        Assert.Equal("free", upper.PlanId);
        Assert.False(upper.CanUseAI);

        var upperEnterprise = SubscriptionPlanCatalog.GetPlanFeatures("ENTERPRISE");
        Assert.Equal("free", upperEnterprise.PlanId);
        Assert.False(upperEnterprise.CanAccessAPI);
        Assert.False(upperEnterprise.CanCreateScrapers);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("pro ")]
    [InlineData("enterprise-annual")]
    [InlineData("premium")]
    public void GetPlanFeatures_UnknownPlanId_FallsBackToFreeWithoutThrowing(string planId)
    {
        var f = SubscriptionPlanCatalog.GetPlanFeatures(planId);

        Assert.Equal("free", f.PlanId);
        Assert.Equal("Free", f.PlanName);
        Assert.Equal(5, f.MaxFavorites);
        Assert.Equal(3, f.MaxAlerts);
        Assert.Equal(1, f.MaxSavedSearches);
        Assert.False(f.CanUseAI);
        Assert.False(f.CanUseSMS);
        Assert.False(f.CanExportCSV);
        Assert.False(f.CanExportExcelPdf);
        Assert.False(f.CanCreateScrapers);
        Assert.False(f.CanAccessAPI);
    }

    [Fact]
    public void GetPlanFeatures_RandomGuidPlanId_FallsBackToFree()
    {
        var f = SubscriptionPlanCatalog.GetPlanFeatures(Guid.NewGuid().ToString());

        Assert.Equal("free", f.PlanId);
        Assert.False(f.CanUseAI);
        Assert.Equal(3, f.MaxAlerts);
    }

    [Fact]
    public void GetPlanFeatures_ReturnsAFreshInstanceEachCall_SoCallersCannotMutateTheCatalog()
    {
        var first = SubscriptionPlanCatalog.GetPlanFeatures("pro");
        first.CanUseAI = false;
        first.MaxAlerts = 0;

        var second = SubscriptionPlanCatalog.GetPlanFeatures("pro");

        Assert.NotSame(first, second);
        Assert.True(second.CanUseAI);
        Assert.Equal(-1, second.MaxAlerts);
        Assert.True(SubscriptionPlanCatalog.PredefinedPlans["pro"].CanUseAI);
    }

    // ---------------------------------------------------------------------
    // MapPlanConfigToDto
    // ---------------------------------------------------------------------

    [Fact]
    public void MapPlanConfigToDto_NormalisesCurrencyToUpperCase()
    {
        // SubscriptionPlanConfiguration's type default is the lower-case "usd"; the DTO
        // contract is upper-case.
        var config = new SubscriptionPlanConfiguration { Id = "x", Name = "X" };
        Assert.Equal("usd", config.Currency);

        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(config);

        Assert.Equal("USD", dto.Currency);
    }

    [Theory]
    [InlineData("usd", "USD")]
    [InlineData("eur", "EUR")]
    [InlineData("gBp", "GBP")]
    [InlineData("USD", "USD")]
    [InlineData("", "")]
    public void MapPlanConfigToDto_CurrencyUpperCasingIsExact(string input, string expected)
    {
        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(
            new SubscriptionPlanConfiguration { Currency = input });

        Assert.Equal(expected, dto.Currency);
    }

    [Fact]
    public void MapPlanConfigToDto_CopiesEveryScalarFieldOfTheConfiguration()
    {
        var config = new SubscriptionPlanConfiguration
        {
            Id = "custom",
            Name = "Custom",
            Description = "A bespoke tier",
            Price = 12.34m,
            Currency = "eur",
            Interval = "year",
            Features = new[] { "One", "Two" },
            MaxFavorites = 7,
            MaxAlerts = 8,
            MaxSavedSearches = 9,
            CanUseAI = true,
            CanUseSMS = false,
            CanExportCSV = true,
            CanExportExcelPdf = false,
            CanCreateScrapers = true,
            CanAccessAPI = false,
            IsPopular = true,
            SortOrder = 42,
            TrialPeriodDays = 14,
            SetupFee = 99.5m
        };

        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(config, "prod_123", "price_456");

        Assert.Equal("custom", dto.Id);
        Assert.Equal("Custom", dto.Name);
        Assert.Equal("A bespoke tier", dto.Description);
        Assert.Equal(12.34m, dto.Price);
        Assert.Equal("EUR", dto.Currency);
        Assert.Equal("year", dto.Interval);
        Assert.Equal(new List<string> { "One", "Two" }, dto.Features);
        Assert.Equal(7, dto.MaxFavorites);
        Assert.Equal(8, dto.MaxAlerts);
        Assert.Equal(9, dto.MaxSavedSearches);
        Assert.True(dto.CanUseAI);
        Assert.False(dto.CanUseSMS);
        Assert.True(dto.CanExportCSV);
        Assert.False(dto.CanExportExcelPdf);
        Assert.True(dto.CanCreateScrapers);
        Assert.False(dto.CanAccessAPI);
        Assert.True(dto.IsPopular);
        Assert.Equal("prod_123", dto.StripeProductId);
        Assert.Equal("price_456", dto.StripePriceId);
        Assert.Equal(14, dto.TrialPeriodDays);
        Assert.Equal(99.5m, dto.SetupFee);
    }

    [Fact]
    public void MapPlanConfigToDto_OmittedStripeIdentifiers_BecomeEmptyStringsNotNull()
    {
        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(
            new SubscriptionPlanConfiguration { Id = "free", Name = "Free" });

        Assert.Equal(string.Empty, dto.StripeProductId);
        Assert.Equal(string.Empty, dto.StripePriceId);
    }

    [Fact]
    public void MapPlanConfigToDto_NullStripeIdentifiers_BecomeEmptyStringsNotNull()
    {
        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(
            new SubscriptionPlanConfiguration { Id = "free" }, null, null);

        Assert.Equal(string.Empty, dto.StripeProductId);
        Assert.Equal(string.Empty, dto.StripePriceId);
    }

    [Fact]
    public void MapPlanConfigToDto_FeaturesIsACopy_MutatingTheDtoDoesNotTouchTheConfiguration()
    {
        var config = SubscriptionPlanCatalog.PredefinedPlans["pro"];
        var originalFeatureCount = config.Features.Length;

        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(config);
        dto.Features.Add("Injected by a caller");
        dto.Features[0] = "Overwritten";

        Assert.Equal(originalFeatureCount + 1, dto.Features.Count);
        Assert.Equal(originalFeatureCount, config.Features.Length);
        Assert.Equal("Everything in Basic", config.Features[0]);
        Assert.Equal("Everything in Basic", SubscriptionPlanCatalog.PredefinedPlans["pro"].Features[0]);

        // The assertions above are guaranteed by the types alone (Features is a string[]
        // on the configuration and a List<string> on the DTO, so ToList() cannot alias).
        // What is NOT type-guaranteed — and what actually regressed in similar mapping
        // code — is two DTOs sharing one list because someone memoised the projection.
        // Pin per-call instance isolation so a cache cannot be introduced silently.
        var first = SubscriptionPlanCatalog.MapPlanConfigToDto(config);
        var second = SubscriptionPlanCatalog.MapPlanConfigToDto(config);
        Assert.NotSame(first.Features, second.Features);

        first.Features.Add("Injected into the first DTO only");
        Assert.Equal(originalFeatureCount + 1, first.Features.Count);
        Assert.Equal(originalFeatureCount, second.Features.Count);
    }

    [Fact]
    public void MapPlanConfigToDto_IsDeterministic_TwoCallsProduceEqualDtos()
    {
        var config = SubscriptionPlanCatalog.PredefinedPlans["enterprise"];

        var a = SubscriptionPlanCatalog.MapPlanConfigToDto(config, "p", "q");
        var b = SubscriptionPlanCatalog.MapPlanConfigToDto(config, "p", "q");

        Assert.NotSame(a, b);
        Assert.NotSame(a.Features, b.Features);
        Assert.Equal(a.Id, b.Id);
        Assert.Equal(a.Price, b.Price);
        Assert.Equal(a.Currency, b.Currency);
        Assert.Equal(a.Features, b.Features);
        Assert.Equal(a.MaxAlerts, b.MaxAlerts);
        Assert.Equal(a.CanAccessAPI, b.CanAccessAPI);
    }

    [Theory]
    [MemberData(nameof(AllPlanIds))]
    public void MapPlanConfigToDto_RoundTripsEveryCatalogPlanWithoutLoss(string planId)
    {
        var config = SubscriptionPlanCatalog.PredefinedPlans[planId];
        var dto = SubscriptionPlanCatalog.MapPlanConfigToDto(config);

        Assert.Equal(config.Id, dto.Id);
        Assert.Equal(config.Name, dto.Name);
        Assert.Equal(config.Description, dto.Description);
        Assert.Equal(config.Price, dto.Price);
        Assert.Equal(config.Currency.ToUpperInvariant(), dto.Currency);
        Assert.Equal(config.Interval, dto.Interval);
        Assert.Equal(config.Features.ToList(), dto.Features);
        Assert.Equal(config.MaxFavorites, dto.MaxFavorites);
        Assert.Equal(config.MaxAlerts, dto.MaxAlerts);
        Assert.Equal(config.MaxSavedSearches, dto.MaxSavedSearches);
        Assert.Equal(config.CanUseAI, dto.CanUseAI);
        Assert.Equal(config.CanUseSMS, dto.CanUseSMS);
        Assert.Equal(config.CanExportCSV, dto.CanExportCSV);
        Assert.Equal(config.CanExportExcelPdf, dto.CanExportExcelPdf);
        Assert.Equal(config.CanCreateScrapers, dto.CanCreateScrapers);
        Assert.Equal(config.CanAccessAPI, dto.CanAccessAPI);
        Assert.Equal(config.IsPopular, dto.IsPopular);
        Assert.Equal(config.Purchasable, dto.Purchasable);
        Assert.Equal(config.TrialPeriodDays, dto.TrialPeriodDays);
        Assert.Equal(config.SetupFee, dto.SetupFee);
    }

    // ---------------------------------------------------------------------
    // Capability monotonicity across the paid ladder
    // ---------------------------------------------------------------------

    [Fact]
    public void PlanLadder_CapabilitiesAreMonotonicallyNonDecreasing_FreeToEnterprise()
    {
        // A higher tier must never lose a capability a lower tier has. Nothing else
        // asserts this, and it is the invariant an accidental catalog edit breaks.
        var ladder = new[] { "free", "basic", "pro", "enterprise" }
            .Select(SubscriptionPlanCatalog.GetPlanFeatures)
            .ToArray();

        for (var i = 1; i < ladder.Length; i++)
        {
            var lower = ladder[i - 1];
            var upper = ladder[i];

            Assert.True(!lower.CanUseAI || upper.CanUseAI, $"{upper.PlanId} lost CanUseAI");
            Assert.True(!lower.CanUseSMS || upper.CanUseSMS, $"{upper.PlanId} lost CanUseSMS");
            Assert.True(!lower.CanExportCSV || upper.CanExportCSV, $"{upper.PlanId} lost CanExportCSV");
            Assert.True(!lower.CanExportExcelPdf || upper.CanExportExcelPdf, $"{upper.PlanId} lost CanExportExcelPdf");
            Assert.True(!lower.CanCreateScrapers || upper.CanCreateScrapers, $"{upper.PlanId} lost CanCreateScrapers");
            Assert.True(!lower.CanAccessAPI || upper.CanAccessAPI, $"{upper.PlanId} lost CanAccessAPI");

            AssertLimitNotReduced(lower.MaxFavorites, upper.MaxFavorites, upper.PlanId, nameof(PlanFeatures.MaxFavorites));
            AssertLimitNotReduced(lower.MaxAlerts, upper.MaxAlerts, upper.PlanId, nameof(PlanFeatures.MaxAlerts));
            AssertLimitNotReduced(lower.MaxSavedSearches, upper.MaxSavedSearches, upper.PlanId, nameof(PlanFeatures.MaxSavedSearches));
        }
    }

    // ---------------------------------------------------------------------
    // S05 (FIND-082) — plan/interval price mapping
    // ---------------------------------------------------------------------

    public static TheoryData<string, string, decimal?> PriceForCases = new()
    {
        { "free", "month", 0m },
        { "free", "year", null },
        { "basic", "month", 9m },
        { "basic", "year", 90m },
        { "pro", "month", 29m },
        { "pro", "year", 290m },
        { "enterprise", "month", 99m },
        { "enterprise", "year", 990m },
        { "free", "week", null },
        { "basic", "unknown", null },
    };

    [Theory]
    [MemberData(nameof(PriceForCases))]
    public void PriceFor_ReturnsCorrectAmount_ForEveryPlanAndInterval(string planId, string interval, decimal? expected) =>
        SubscriptionPlanCatalog.PredefinedPlans[planId].PriceFor(interval).Should().Be(expected,
            $"{planId} {interval}");

    [Theory]
    [InlineData("free", "month", 0)]
    [InlineData("basic", "month", 900)]
    [InlineData("basic", "year", 9000)]
    [InlineData("pro", "month", 2900)]
    [InlineData("pro", "year", 29000)]
    [InlineData("enterprise", "month", 9900)]
    [InlineData("enterprise", "year", 99000)]
    public void UnitAmountFor_ReturnsStripeUnitAmount_ForEveryPaidPlanAndInterval(string planId, string interval, long expectedCents)
    {
        var actual = SubscriptionPlanCatalog.PredefinedPlans[planId].UnitAmountFor(interval);
        actual.Should().Be(expectedCents, $"{planId} {interval}");
    }

    [Fact]
    public void UnitAmountFor_ReturnsNull_ForFreePlanAnnual()
    {
        SubscriptionPlanCatalog.PredefinedPlans["free"].UnitAmountFor(BillingInterval.Year).Should().BeNull();
    }

    [Theory]
    [InlineData("free", "month")]
    [InlineData("basic", "month")]
    [InlineData("basic", "year")]
    [InlineData("pro", "month")]
    [InlineData("pro", "year")]
    [InlineData("enterprise", "month")]
    [InlineData("enterprise", "year")]
    public void Intervals_Property_ReturnsCorrectSet_ForEveryPlan(string planId, string expectedInterval)
    {
        var plan = SubscriptionPlanCatalog.PredefinedPlans[planId];
        plan.Intervals.Should().Contain(expectedInterval);
    }

    [Fact]
    public void Intervals_Property_FreePlanHasOnlyMonthly()
    {
        SubscriptionPlanCatalog.PredefinedPlans["free"].Intervals.Should().Equal(BillingInterval.Month);
    }

    [Fact]
    public void Intervals_Property_AllPaidPlansHaveMonthlyAndYearly()
    {
        foreach (var (id, plan) in SubscriptionPlanCatalog.PredefinedPlans.Where(kv => kv.Value.Purchasable))
        {
            plan.Intervals.Should().Equal(new[] { BillingInterval.Month, BillingInterval.Year },
                $"{id} should support both intervals");
        }
    }

    [Fact]
    public void AnnualMonthsCharged_IsTen_TwoMonthsFree()
    {
        SubscriptionPlanCatalog.AnnualMonthsCharged.Should().Be(10m);
    }

    [Fact]
    public void AnnualPrice_ForEveryPaidPlanEqualsMonthlyPriceTimesAnnualMonthsCharged()
    {
        foreach (var (id, plan) in SubscriptionPlanCatalog.PredefinedPlans.Where(kv => kv.Value.Purchasable))
        {
            plan.AnnualPrice.Should().Be(plan.Price * SubscriptionPlanCatalog.AnnualMonthsCharged,
                $"{id} annual price must equal monthly × {SubscriptionPlanCatalog.AnnualMonthsCharged}");
        }
    }

    [Fact]
    public void PriceFor_MonthAndYearAreConsistentWithAnnualMonthsCharged()
    {
        foreach (var (id, plan) in SubscriptionPlanCatalog.PredefinedPlans.Where(kv => kv.Value.Purchasable))
        {
            var monthly = plan.PriceFor(BillingInterval.Month);
            var yearly = plan.PriceFor(BillingInterval.Year);
            yearly.Should().Be(monthly * SubscriptionPlanCatalog.AnnualMonthsCharged,
                $"{id}: PriceFor(year) must equal PriceFor(month) × AnnualMonthsCharged");
        }
    }

    // ---------------------------------------------------------------------
    // BillingInterval.Describe
    // ---------------------------------------------------------------------

    [Theory]
    [InlineData(null, "monthly")]
    [InlineData("", "monthly")]
    [InlineData("month", "monthly")]
    [InlineData("monthly", "monthly")]
    [InlineData("year", "yearly")]
    [InlineData("yearly", "yearly")]
    [InlineData("annual", "yearly")]
    [InlineData("annually", "yearly")]
    [InlineData("WEEK", "monthly")]
    public void Describe_ReturnsCorrectAdverb_ForEveryNormalizedInterval(string? input, string expected) =>
        BillingInterval.Describe(input).Should().Be(expected, $"{input ?? "null"} → {expected}");

    [Fact]
    public void Describe_UnknownInterval_FallsBackToMonthly()
    {
        BillingInterval.Describe("fortnight").Should().Be("monthly",
            "Describe delegates to Normalize; unknown intervals map to monthly");
    }

    /// <summary>-1 means unlimited, so it dominates every finite limit.</summary>
    private static void AssertLimitNotReduced(int lower, int upper, string planId, string field)
    {
        if (lower == -1)
        {
            Assert.True(upper == -1, $"{planId} reduced {field} from unlimited to {upper}");
            return;
        }

        Assert.True(upper == -1 || upper >= lower, $"{planId} reduced {field} from {lower} to {upper}");
    }
}
