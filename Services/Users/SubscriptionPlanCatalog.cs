using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// Read-only catalog of predefined subscription plans and the
/// <see cref="SubscriptionPlanConfiguration"/> → <see cref="SubscriptionPlanDto"/>
/// mapping. Internal static helper extracted from the old
/// SubscriptionManagementService god-class (T-0688) so every narrow
/// subscription service shares the same canonical plan matrix without
/// duplicating dictionaries.
/// </summary>
internal static class SubscriptionPlanCatalog
{
    /// <summary>
    /// Predefined subscription plans — matches the monetization tier structure.
    /// Edit here + redeploy to change pricing/features (the admin UI is read-only
    /// for this exact reason; see <c>AdminSubscriptionsController.UpdatePlan</c>).
    /// S06 (FIND-104): this is the PUBLIC product catalog — what <c>/plans</c> lists and
    /// what gets a Stripe product. Only entries marked
    /// <see cref="SubscriptionPlanConfiguration.Purchasable"/> can be bought; internal test
    /// plans live in <see cref="Testing.E2EFixturePlans"/> and are never listed or sold.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, SubscriptionPlanConfiguration> PredefinedPlans =
        new Dictionary<string, SubscriptionPlanConfiguration>
        {
            ["free"] = new()
            {
                Id = "free",
                Name = "Free",
                Description = "Browse all listings for free",
                Price = 0m,
                Currency = "USD",
                Interval = "month",
                Features = new[]
                {
                    "Browse ALL listings",
                    "Search with all filters",
                    "View full boat details",
                    "View price history",
                    "5 saved favorites",
                    "3 price alerts (email)",
                    "1 saved search"
                },
                MaxFavorites = 5,
                // W3-3: aligned with the enforcement values the user actually
                // gets at runtime. The earlier 1 alert / 0 saved searches was
                // a deliberate bump (see SubscriptionEnforcementService comment
                // history) but the catalog kept showing the lower marketing
                // numbers, leaving free users confused that the UI offered
                // more than the brochure. Single source now.
                MaxAlerts = 3,
                MaxSavedSearches = 1,
                CanUseAI = false,
                CanUseSMS = false,
                CanExportCSV = false,
                CanExportExcelPdf = false,
                CanCreateScrapers = false,
                CanAccessAPI = false,
                IsPopular = false,
                SortOrder = 0
            },
            ["basic"] = new()
            {
                Id = "basic",
                Purchasable = true,
                Name = "Basic",
                Description = "For serious buyers who want organization",
                Price = 9m,
                Currency = "USD",
                Interval = "month",
                AnnualPrice = 90m,
                Features = new[]
                {
                    "Everything in Free",
                    "Unlimited favorites",
                    "10 price alerts (email)",
                    "5 saved searches",
                    "CSV export"
                },
                MaxFavorites = -1, // Unlimited
                MaxAlerts = 10,
                MaxSavedSearches = 5,
                CanUseAI = false,
                CanUseSMS = false,
                CanExportCSV = true,
                CanExportExcelPdf = false,
                CanCreateScrapers = false,
                CanAccessAPI = false,
                IsPopular = false,
                SortOrder = 1
            },
            ["pro"] = new()
            {
                Id = "pro",
                Purchasable = true,
                Name = "Pro",
                Description = "AI-powered insights for power users",
                Price = 29m,
                Currency = "USD",
                Interval = "month",
                AnnualPrice = 290m,
                Features = new[]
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
                MaxFavorites = -1, // Unlimited
                MaxAlerts = -1, // Unlimited
                MaxSavedSearches = -1, // Unlimited
                CanUseAI = true,
                CanUseSMS = true,
                CanExportCSV = true,
                CanExportExcelPdf = true,
                CanCreateScrapers = false,
                CanAccessAPI = false,
                IsPopular = true,
                SortOrder = 2
            },
            ["enterprise"] = new()
            {
                Id = "enterprise",
                Purchasable = true,
                Name = "Enterprise",
                Description = "For brokers, dealers, and professionals",
                Price = 99m,
                Currency = "USD",
                Interval = "month",
                AnnualPrice = 990m,
                Features = new[]
                {
                    "Everything in Pro",
                    "Custom scrapers",
                    "Bulk export",
                    "API access",
                    "Priority support"
                },
                MaxFavorites = -1, // Unlimited
                MaxAlerts = -1, // Unlimited
                MaxSavedSearches = -1, // Unlimited
                CanUseAI = true,
                CanUseSMS = true,
                CanExportCSV = true,
                CanExportExcelPdf = true,
                CanCreateScrapers = true,
                CanAccessAPI = true,
                IsPopular = false,
                SortOrder = 3
            },
        };

    /// <summary>
    /// S05 (FIND-082): annual price of each paid plan — two months free, the "Save 17%"
    /// the pricing page has always advertised (annual = 10 × monthly). The amounts are
    /// owner question Q3 in docs/history/REFACTOR_PLAN.md; changing them is an edit here + redeploy, and
    /// the next process start creates the new Stripe price (the lookup matches the amount,
    /// so a stale price is never charged).
    /// </summary>
    public const decimal AnnualMonthsCharged = 10m;

    /// <summary>
    /// S04 (FIND-106): the catalog plan named by a Stripe object's <c>plan_id</c> metadata
    /// (the app stamps it on every product and price it creates), or null when absent or not
    /// a catalog plan.
    /// </summary>
    public static string? PlanIdFromMetadata(IDictionary<string, string>? metadata) =>
        metadata != null
        && metadata.TryGetValue("plan_id", out var planId)
        && !string.IsNullOrEmpty(planId)
        && PredefinedPlans.ContainsKey(planId)
            ? planId
            : null;

    /// <summary>
    /// S06 (FIND-104): the plan <paramref name="planId"/> names when it can be bought through
    /// checkout — a public catalog plan marked <see cref="SubscriptionPlanConfiguration.Purchasable"/>.
    /// Throws <see cref="PlanNotPurchasableException"/> (a 400 <c>PLAN_NOT_PURCHASABLE</c>) for
    /// anything else: an unknown id, the Free plan and internal fixture plans alike.
    /// </summary>
    public static SubscriptionPlanConfiguration RequirePurchasable(string? planId)
    {
        if (string.IsNullOrEmpty(planId) || !PredefinedPlans.TryGetValue(planId, out var plan))
        {
            throw new PlanNotPurchasableException(planId ?? string.Empty, $"Invalid plan ID: {planId}");
        }

        if (!plan.Purchasable)
        {
            throw new PlanNotPurchasableException(planId, plan.Price == 0m
                ? $"The {plan.Name} plan does not require checkout"
                : $"Plan {planId} is not available for purchase");
        }

        return plan;
    }

    /// <summary>
    /// S06 (FIND-104): the plans that get a Stripe product and prices at startup — every
    /// purchasable plan, plus Free, which a plan change downgrades onto (S05 review). Internal
    /// fixture plans are not in the catalog and never become Stripe products.
    /// </summary>
    public static IEnumerable<SubscriptionPlanConfiguration> StripeBackedPlans =>
        PredefinedPlans.Values.Where(p => p.Purchasable || p.Id == FreePlanId);

    /// <summary>
    /// S10 (FIND-103): whether moving a live subscription from <paramref name="fromPlanId"/> on
    /// <paramref name="fromInterval"/> to <paramref name="toPlanId"/> on <paramref name="toInterval"/>
    /// is a downgrade — applied at the end of the paid period rather than now. A lower tier
    /// (<see cref="SubscriptionPlanConfiguration.SortOrder"/>) is a downgrade and a higher one an
    /// upgrade, whatever the intervals; on the same tier, annual → monthly is a downgrade (the
    /// customer already paid for the year) and monthly → annual an upgrade. A plan outside the
    /// catalog on either side is not a downgrade (the change applies now, as before S10).
    /// </summary>
    public static bool IsDowngrade(string fromPlanId, string? fromInterval, string toPlanId, string? toInterval)
    {
        if (!PredefinedPlans.TryGetValue(fromPlanId, out var from) || !PredefinedPlans.TryGetValue(toPlanId, out var to))
        {
            return false;
        }

        if (to.SortOrder != from.SortOrder)
        {
            return to.SortOrder < from.SortOrder;
        }

        return BillingInterval.Normalize(fromInterval) == BillingInterval.Year
               && BillingInterval.Normalize(toInterval) == BillingInterval.Month;
    }

    /// <summary>The implicit plan of a user with no live subscription.</summary>
    public const string FreePlanId = "free";

    /// <summary>
    /// The plan a stored subscription row entitles its holder to: a public catalog plan, or an
    /// internal fixture plan (<see cref="Testing.E2EFixturePlans"/>) the E2E seeder assigns.
    /// Null for an unknown id. Entitlement reads only — never listing, checkout or Stripe.
    /// </summary>
    public static SubscriptionPlanConfiguration? ResolveEntitlementPlan(string? planId) =>
        string.IsNullOrEmpty(planId)
            ? null
            : PredefinedPlans.GetValueOrDefault(planId) ?? Testing.E2EFixturePlans.Plans.GetValueOrDefault(planId);

    /// <summary>
    /// W3-3: project a <see cref="SubscriptionPlanConfiguration"/> into the
    /// <see cref="PlanFeatures"/> shape the enforcement service speaks. This
    /// is the catalog → enforcement adapter that lets the enforcement
    /// service stop maintaining a parallel hardcoded dictionary.
    /// </summary>
    public static PlanFeatures GetPlanFeatures(string planId)
    {
        var config = ResolveEntitlementPlan(planId)
                  ?? PredefinedPlans["free"];
        return new PlanFeatures
        {
            MaxFavorites = config.MaxFavorites,
            MaxAlerts = config.MaxAlerts,
            MaxSavedSearches = config.MaxSavedSearches,
            CanUseAI = config.CanUseAI,
            CanUseSMS = config.CanUseSMS,
            CanExportCSV = config.CanExportCSV,
            CanExportExcelPdf = config.CanExportExcelPdf,
            CanCreateScrapers = config.CanCreateScrapers,
            CanAccessAPI = config.CanAccessAPI,
            PlanId = config.Id,
            PlanName = config.Name,
        };
    }

    public static SubscriptionPlanDto MapPlanConfigToDto(
        SubscriptionPlanConfiguration config,
        string? stripeProductId = null,
        string? stripePriceId = null)
    {
        return new SubscriptionPlanDto
        {
            Id = config.Id,
            Name = config.Name,
            Description = config.Description,
            Price = config.Price,
            Currency = config.Currency.ToUpper(),
            Interval = config.Interval,
            AnnualPrice = config.AnnualPrice,
            Intervals = config.Intervals.ToList(),
            Features = config.Features.ToList(),
            MaxFavorites = config.MaxFavorites,
            MaxAlerts = config.MaxAlerts,
            MaxSavedSearches = config.MaxSavedSearches,
            CanUseAI = config.CanUseAI,
            CanUseSMS = config.CanUseSMS,
            CanExportCSV = config.CanExportCSV,
            CanExportExcelPdf = config.CanExportExcelPdf,
            CanCreateScrapers = config.CanCreateScrapers,
            CanAccessAPI = config.CanAccessAPI,
            IsPopular = config.IsPopular,
            Purchasable = config.Purchasable,
            StripeProductId = stripeProductId ?? string.Empty,
            StripePriceId = stripePriceId ?? string.Empty,
            TrialPeriodDays = config.TrialPeriodDays,
            SetupFee = config.SetupFee
        };
    }
}

/// <summary>
/// S05 (FIND-082): the recurring intervals a plan is sold on, spelled as Stripe spells
/// <c>price.recurring.interval</c>.
/// </summary>
public static class BillingInterval
{
    public const string Month = "month";
    public const string Year = "year";

    /// <summary>
    /// The Stripe interval a client asked for: null/empty means monthly (the default every
    /// pre-S05 caller relies on); <c>month</c>/<c>monthly</c> and <c>year</c>/<c>yearly</c>/<c>annual</c>
    /// are accepted case-insensitively. Anything else is null — the caller answers 400.
    /// </summary>
    public static string? Normalize(string? interval)
    {
        if (string.IsNullOrWhiteSpace(interval))
        {
            return Month;
        }

        return interval.Trim().ToLowerInvariant() switch
        {
            "month" or "monthly" => Month,
            "year" or "yearly" or "annual" or "annually" => Year,
            _ => null,
        };
    }

    /// <summary>The adverb the billing UI shows for a stored interval ("monthly" / "yearly").</summary>
    public static string Describe(string? interval) =>
        Normalize(interval) == Year ? "yearly" : "monthly";
}

// Supporting classes (moved out of the now-deleted SubscriptionManagementService god-class)

public class SubscriptionPlanConfiguration
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string Currency { get; set; } = "usd";
    /// <summary>Interval of <see cref="Price"/> — always <see cref="BillingInterval.Month"/>.</summary>
    public string Interval { get; set; } = BillingInterval.Month;

    /// <summary>
    /// S05 (FIND-082): price per year, or null when the plan is not sold annually
    /// (free and internal test plans).
    /// </summary>
    public decimal? AnnualPrice { get; set; }

    public string[] Features { get; set; } = Array.Empty<string>();

    /// <summary>The billing intervals this plan can be bought on.</summary>
    public IEnumerable<string> Intervals =>
        AnnualPrice.HasValue
            ? new[] { BillingInterval.Month, BillingInterval.Year }
            : new[] { BillingInterval.Month };

    /// <summary>
    /// S05 (FIND-082): the catalog amount charged per <paramref name="interval"/>, or null
    /// when the plan is not sold on it. <paramref name="interval"/> must be normalised
    /// (<see cref="BillingInterval.Normalize"/>).
    /// </summary>
    public decimal? PriceFor(string interval) => interval switch
    {
        BillingInterval.Month => Price,
        BillingInterval.Year => AnnualPrice,
        _ => null,
    };

    /// <summary><see cref="PriceFor"/> in the smallest currency unit, as Stripe stores it.</summary>
    public long? UnitAmountFor(string interval) =>
        PriceFor(interval) is { } amount ? (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero) : null;

    // Numeric limits (-1 for unlimited, 0 for none)
    public int MaxFavorites { get; set; }
    public int MaxAlerts { get; set; }
    public int MaxSavedSearches { get; set; }

    // Feature flags
    public bool CanUseAI { get; set; }
    public bool CanUseSMS { get; set; }
    public bool CanExportCSV { get; set; }
    public bool CanExportExcelPdf { get; set; }
    public bool CanCreateScrapers { get; set; }
    public bool CanAccessAPI { get; set; }

    public bool IsPopular { get; set; }

    /// <summary>
    /// S06 (FIND-104): true when checkout may sell this plan — public paid plans only. Free is
    /// listed but not bought; internal fixture plans are neither listed nor bought.
    /// </summary>
    public bool Purchasable { get; set; }

    public int SortOrder { get; set; }
    public int TrialPeriodDays { get; set; } = 0;
    public decimal SetupFee { get; set; } = 0;
}

public class UserUsageMetrics
{
    public string UserId { get; set; } = string.Empty;
    public int FavoritesUsed { get; set; }
    public int AlertsUsed { get; set; }
    public int SavedSearchesUsed { get; set; }
    public DateTime LastUpdated { get; set; }
}
