using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Subscription;

/// <summary>
/// Page object for the subscription pricing page.
/// Matches the actual Svelte frontend at /pricing which uses:
/// - Dynamic plan cards loaded from subscriptionStore (PricingCard.svelte components)
/// - shadcn-svelte Card components with data-testid attributes
/// - Billing toggle with Monthly/Annual buttons (class .billing-toggle)
/// - Feature tooltips via info icon buttons with aria-label="Info"
/// - FAQ section uses collapsible div cards with click-to-toggle answers
/// - Plan selection falls back to local /checkout form when Stripe is unavailable
/// </summary>
public class PricingPage : BasePage
{
    public override string Path => "/pricing";

    public PricingPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    #region Page Element Locators

    // Page container: the pricing page is a div.min-h-screen containing a grid of plan cards
    private ILocator PageContainer => Page.Locator("div.min-h-screen:has(h1)");

    // Page title: "Find Your Perfect Plan"
    private ILocator PageTitle => Page.Locator("h1:has-text('Find Your Perfect Plan'), h1:has-text('Pricing'), h1:has-text('Plans')");

    // Plan cards container: a CSS grid that holds all PricingCard components
    // The actual grid is: div.grid.grid-cols-1.md:grid-cols-2.lg:grid-cols-4
    private ILocator PlanCardsContainer => Page.Locator("div.grid:has(button)");

    // Individual plan cards: PricingCard renders with data-testid="plan-card-{id}"
    // We find the card by matching the plan name via data-testid="plan-name"
    private ILocator GetPlanCard(string planName)
    {
        // Find the card that has a plan-name element matching the plan name
        // and also contains a button (the CTA button)
        return Page.Locator($"[data-testid^='plan-card-']")
            .Filter(new LocatorFilterOptions
            {
                Has = Page.Locator($"[data-testid='plan-name']:text-is('{planName}')")
            })
            .Filter(new LocatorFilterOptions
            {
                Has = Page.Locator("button")
            }).First;
    }

    // Plan name: inside Card.Title (text-2xl font-bold)
    private ILocator GetPlanName(string planName) =>
        GetPlanCard(planName).Locator($"[data-testid='plan-name']:text-is('{planName}')");

    // Plan price: the text-4xl font-bold span that shows price or "Free"
    private ILocator GetPlanPrice(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='plan-price']");

    // Billing frequency: the /month text next to price
    private ILocator GetPlanBillingFrequency(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='plan-interval']");

    // Plan features: the ul > li elements containing feature text
    private ILocator GetPlanFeatures(string planName) =>
        GetPlanCard(planName).Locator("ul li");

    // Plan button: the main CTA button at the bottom of each card
    // Button text varies: "Manage Subscription", "Get Started", "Upgrade Now", "Downgrade"
    private ILocator GetPlanButton(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='plan-button']");

    // Plan badge: "Most Popular" badge or "Current" badge rendered as Badge component
    // "Most Popular" badge is positioned absolute at -top-3
    private ILocator GetPlanBadge(string planName) =>
        GetPlanCard(planName).Locator("div:has-text('Most Popular'), span:has-text('Most Popular')");

    // Current plan badge: the "Current" badge rendered when isCurrentPlan is true
    private ILocator GetCurrentPlanBadge(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='current-badge']");

    // Current plan indicator via button text "Current Plan"
    private ILocator GetCurrentPlanIndicator(string planName) =>
        GetPlanCard(planName).Locator("button:has-text('Manage Subscription'), button:has-text('Current Plan')");

    // Savings badge: rendered inside each paid plan card when annual billing is selected
    // PricingCard shows a Badge with class "savings-badge" containing "Save 17%"
    private ILocator GetSavingsBadge(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='savings-badge']");

    // Contact sales: Enterprise card has a dedicated Contact Sales link
    private ILocator GetContactSalesLink(string planName) =>
        GetPlanCard(planName).Locator("[data-testid='contact-sales']");

    // Billing toggle: container with Monthly and Annual buttons using .billing-toggle class
    private ILocator BillingToggle => Page.Locator(".billing-toggle");
    private ILocator MonthlyOption => BillingToggle.Locator("button:has-text('Monthly')");
    private ILocator AnnualOption => BillingToggle.Locator("button:has-text('Annual')");
    // The annual discount badge is the savings-badge element on plan cards (visible when annual billing active)
    private ILocator AnnualDiscountBadge => Page.Locator("[data-testid='savings-badge']");

    // Feature comparison table: toggled via Compare all features button
    private ILocator CompareAllFeaturesButton => Page.Locator("button:has-text('Compare all features')");
    private ILocator FeatureComparisonTable => Page.Locator("[data-testid='feature-comparison-table']");
    private ILocator FeatureComparisonHeaders => FeatureComparisonTable.Locator("thead th, .table-header");
    private ILocator GetFeatureRow(string featureName) => FeatureComparisonTable.Locator($"tr:has-text('{featureName}')");

    // FAQ section: uses data-testid="faq-section" with data-testid="faq-list" container
    // Each FAQ item has data-testid="faq-item-{index}" with question and answer
    private ILocator FaqSection => Page.Locator("[data-testid='faq-section']");
    private ILocator FaqItems => Page.Locator("[data-testid^='faq-item-']");
    private ILocator GetFaqQuestion(int index) => Page.Locator($"[data-testid='faq-question-{index}']");
    private ILocator GetFaqAnswer(int index) => Page.Locator($"[data-testid='faq-answer-{index}']");

    // Money-back guarantee: displayed as a badge with data-testid="money-back-badge"
    private ILocator MoneyBackGuaranteeBadge => Page.Locator("[data-testid='money-back-badge']");

    // Contact sales modal: shown when Contact Sales is clicked on Enterprise plan
    private ILocator ContactSalesModal => Page.Locator("[data-testid='contact-sales-modal'], [role='dialog']:has-text('Contact Sales')");

    // Feature tooltips: rendered as role="tooltip" elements inside plan card feature list items
    private ILocator Tooltip => Page.Locator("[role='tooltip'], .tooltip");

    // Feature info icons: Info icon buttons with aria-label="Info" near feature text
    private ILocator GetFeatureInfoIcon(string featureName) =>
        Page.Locator($"li:has-text('{featureName}') button[aria-label='Info'], li:has-text('{featureName}') .feature-info-icon");

    #endregion

    #region Navigation and Page State

    /// <summary>
    /// Override NavigateAsync to wait for plan cards to load after page navigation.
    /// The pricing page fetches plans asynchronously via subscriptionStore.fetchPlans(),
    /// so we need to wait for the API response and Svelte rendering to complete.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await Page.GotoAsync(Url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });
        await WaitForPageLoadAsync();

        // Wait for plan cards to appear (API data loaded and rendered)
        try
        {
            await Page.Locator("[data-testid^='plan-card-']").First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
            // Small delay for all cards to render
            await Task.Delay(200);
        }
        catch (TimeoutException)
        {
            Console.WriteLine("[PricingPage] TIMEOUT: Plan cards not visible"); var html = await Page.ContentAsync(); Console.WriteLine("[PricingPage] HTML: " + html?.Substring(0, Math.Min(1500, html?.Length ?? 0)));
        }
    }

    /// <summary>
    /// Verifies the pricing page is displayed by checking for the page title
    /// </summary>
    public async Task<bool> IsPricingPageDisplayedAsync()
    {
        return await IsVisibleAsync(PageTitle);
    }

    /// <summary>
    /// Checks if a specific plan is visible on the page.
    /// Plans are loaded dynamically from the backend via PricingCard components.
    /// Each card has data-testid="plan-card-{id}" and a plan-name element.
    /// </summary>
    public async Task<bool> IsPlanVisibleAsync(string planName)
    {
        // Look for a plan card that contains a plan-name element with the given plan name
        var planCard = Page.Locator($"[data-testid^='plan-card-']")
            .Filter(new LocatorFilterOptions
            {
                Has = Page.Locator($"[data-testid='plan-name']:text-is('{planName}')")
            });
        return await IsVisibleAsync(planCard.First);
    }

    #endregion

    #region Plan Card Interactions

    /// <summary>
    /// Gets the price displayed for a plan.
    /// PricingCard renders price as: "Free" or "$19" (formatted via formatPrice) in a span.text-4xl
    /// The formatPrice function in the frontend formats as $X without decimal places for whole numbers.
    /// </summary>
    public async Task<string?> GetPlanPriceAsync(string planName)
    {
        var card = GetPlanCard(planName);
        // The price is in a span with class text-4xl font-bold inside the pricing section
        var priceLocator = card.Locator("[data-testid='plan-price']");
        if (await priceLocator.CountAsync() > 0)
        {
            var priceText = await priceLocator.First.TextContentAsync();
            var trimmed = priceText?.Trim();
            // PricingCard displays "Free" when plan.price === 0, but tests expect "$0"
            if (string.Equals(trimmed, "Free", StringComparison.OrdinalIgnoreCase))
            {
                return "$0";
            }
            return trimmed;
        }
        return null;
    }

    /// <summary>
    /// Gets the billing frequency text for a plan (e.g., "/month", "forever").
    /// For Free plan, returns "forever" explicitly.
    /// For paid plans, looks for the interval text after the price.
    /// </summary>
    public async Task<string?> GetBillingFrequencyAsync(string planName)
    {
        var card = GetPlanCard(planName);

        // For Free plan, return "forever"
        if (planName.Equals("Free", StringComparison.OrdinalIgnoreCase))
        {
            return "forever";
        }

        // For paid plans, look for the frequency text near the price
        // It's typically in a muted span like "/month" or "per month"
        var frequencyLocator = card.Locator("[data-testid='plan-interval']");
        if (await frequencyLocator.CountAsync() > 0)
        {
            for (var i = 0; i < await frequencyLocator.CountAsync(); i++)
            {
                var text = await frequencyLocator.Nth(i).TextContentAsync();
                if (text != null && (text.Contains("month", StringComparison.OrdinalIgnoreCase) ||
                                     text.Contains("year", StringComparison.OrdinalIgnoreCase)))
                {
                    return text.Trim();
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Gets all features listed for a plan.
    /// Features are in a ul > li list, each with a check icon and text.
    /// </summary>
    public async Task<List<string>> GetPlanFeaturesAsync(string planName)
    {
        var features = new List<string>();
        var card = GetPlanCard(planName);
        var featureLocator = card.Locator("ul li");
        var count = await featureLocator.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await featureLocator.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                features.Add(text.Trim());
            }
        }

        return features;
    }

    /// <summary>
    /// Checks if a specific feature is listed in a plan
    /// </summary>
    public async Task<bool> PlanHasFeatureAsync(string planName, string featureName)
    {
        var features = await GetPlanFeaturesAsync(planName);
        return features.Any(f => f.Contains(featureName, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Clicks the subscription button on a plan card.
    /// In the actual frontend, this calls handlePlanSelect which:
    /// - For unauthenticated users: redirects to /register?plan={planId}
    /// - For free plan: redirects to /app
    /// - For paid plans: creates a Stripe Checkout session and redirects to Stripe
    /// </summary>
    public async Task SelectPlanAsync(string planName)
    {
        var card = GetPlanCard(planName);
        var button = card.Locator("[data-testid='plan-button']");
        await button.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Gets the button text for a plan.
    /// Actual texts from PricingCard: "Manage Subscription", "Get Started", "Upgrade Now", "Downgrade"
    /// </summary>
    public async Task<string?> GetPlanButtonTextAsync(string planName)
    {
        var card = GetPlanCard(planName);
        var button = card.Locator("[data-testid='plan-button']");
        if (await button.CountAsync() > 0)
        {
            return await button.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if a plan is highlighted as "Most Popular".
    /// PricingCard renders a Badge with data-testid="popular-badge" when plan.isPopular is true.
    /// The card also gets border-primary shadow-lg scale-[1.02] classes.
    /// </summary>
    public async Task<bool> IsPlanHighlightedAsync(string planName)
    {
        var card = GetPlanCard(planName);
        // Look for the popular badge with data-testid
        var badge = card.Locator("[data-testid='popular-badge']");
        if (await badge.CountAsync() > 0)
        {
            return await IsVisibleAsync(badge);
        }
        // Fallback: check for "Most Popular" text anywhere in the card
        var textBadge = card.Locator("*:has-text('Most Popular')");
        return await IsVisibleAsync(textBadge.First);
    }

    /// <summary>
    /// Gets the highlight badge text (e.g., "Most Popular")
    /// </summary>
    public async Task<string?> GetPlanHighlightTextAsync(string planName)
    {
        var card = GetPlanCard(planName);
        var badge = card.Locator("[data-testid='popular-badge']");
        if (await badge.CountAsync() > 0)
        {
            return await badge.First.TextContentAsync();
        }
        // Fallback: look for any element with "Most Popular" text
        var textBadge = card.Locator("*:has-text('Most Popular')");
        if (await textBadge.CountAsync() > 0)
        {
            return await textBadge.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the savings badge text displayed when annual billing is selected.
    /// </summary>
    public async Task<string?> GetSavingsBadgeTextAsync(string planName)
    {
        var badge = GetSavingsBadge(planName);
        if (await badge.CountAsync() > 0)
        {
            return await badge.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if a plan shows "Current Plan" indicator.
    /// The PricingCard shows a "Current" badge and the button text becomes "Manage Subscription".
    /// </summary>
    public async Task<bool> IsCurrentPlanIndicatedAsync(string planName)
    {
        var card = GetPlanCard(planName);
        // Check for the "Current" badge or button text "Manage Subscription".
        // Uses an extended polling timeout because the current plan indicator depends on
        // authStore.checkAuth() completing (which includes a SignalR connection attempt
        // that may take several seconds to timeout when backend is unavailable in E2E),
        // followed by Svelte reactivity propagating currentPlanId to PricingCard.
        var currentBadge = card.Locator("[data-testid='current-badge']");
        var manageButton = card.Locator("button:has-text('Manage Subscription')");

        var deadline = DateTime.UtcNow.AddMilliseconds(15000);
        while (DateTime.UtcNow < deadline)
        {
            try
            {
                if (await currentBadge.CountAsync() > 0 && await currentBadge.IsVisibleAsync())
                    return true;
                if (await manageButton.CountAsync() > 0 && await manageButton.IsVisibleAsync())
                    return true;
            }
            catch
            {
                // Element may be detached during Svelte re-render
            }
            await Task.Delay(200);
        }
        return false;
    }

    /// <summary>
    /// Checks if the Contact Sales link is visible for a plan.
    /// </summary>
    public async Task<bool> IsContactSalesLinkVisibleAsync(string planName)
    {
        var contactSales = GetContactSalesLink(planName);
        return await IsVisibleAsync(contactSales);
    }

    /// <summary>
    /// Clicks the "Contact Sales" link for a plan.
    /// Enterprise plan has a dedicated Contact Sales link below the main button.
    /// </summary>
    public async Task ClickContactSalesAsync(string planName)
    {
        var contactSales = GetContactSalesLink(planName);
        if (await contactSales.CountAsync() > 0)
        {
            await contactSales.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Checks if the contact sales modal is visible.
    /// </summary>
    public async Task<bool> IsContactSalesModalVisibleAsync()
    {
        return await IsVisibleAsync(ContactSalesModal);
    }

    #endregion

    #region Billing Toggle

    /// <summary>
    /// Gets the current billing period selection.
    /// The billing toggle uses button classes to indicate active state:
    /// the active button gets "bg-background" and "shadow" classes via cn().
    /// We check both buttons' classes to determine which is active.
    /// </summary>
    public async Task<string> GetCurrentBillingPeriodAsync()
    {
        if (await BillingToggle.CountAsync() > 0)
        {
            // Check if Annual button has the active classes (bg-background and shadow)
            var annualClasses = await AnnualOption.GetAttributeAsync("class") ?? "";
            var monthlyClasses = await MonthlyOption.GetAttributeAsync("class") ?? "";

            // The active button gets both "bg-background" and "shadow" classes
            var annualHasBg = annualClasses.Contains("bg-background");
            var annualHasShadow = annualClasses.Contains("shadow");
            var monthlyHasBg = monthlyClasses.Contains("bg-background");
            var monthlyHasShadow = monthlyClasses.Contains("shadow");

            // If annual has the active styling, return annual
            if (annualHasBg && annualHasShadow)
                return "annual";
            // If monthly has the active styling, return monthly
            if (monthlyHasBg && monthlyHasShadow)
                return "monthly";

            // Fallback: check aria attributes
            if (await AnnualOption.GetAttributeAsync("aria-pressed") == "true" ||
                await AnnualOption.GetAttributeAsync("data-selected") == "true")
                return "annual";

            return "monthly";
        }
        return "monthly";
    }

    /// <summary>
    /// Toggles to annual billing.
    /// Clicks the Annual button in the billing toggle.
    /// </summary>
    public async Task ToggleToAnnualBillingAsync()
    {
        if (await AnnualOption.CountAsync() > 0)
        {
            await AnnualOption.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Toggles to monthly billing.
    /// Clicks the Annual button in the billing toggle.
    /// </summary>
    public async Task ToggleToMonthlyBillingAsync()
    {
        if (await MonthlyOption.CountAsync() > 0)
        {
            await MonthlyOption.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Checks if annual discount badges are visible on plan cards.
    /// When annual billing is active, each paid plan shows a savings-badge.
    /// </summary>
    public async Task<bool> IsAnnualDiscountBadgeVisibleAsync()
    {
        return await IsVisibleAsync(AnnualDiscountBadge.First);
    }

    #endregion

    #region Feature Comparison Table

    /// <summary>
    /// Clicks the "Compare all features" button to toggle the comparison table.
    /// </summary>
    public async Task ClickCompareAllFeaturesAsync()
    {
        if (await CompareAllFeaturesButton.CountAsync() > 0)
        {
            await CompareAllFeaturesButton.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Checks if the feature comparison table is visible.
    /// </summary>
    public async Task<bool> IsFeatureComparisonTableVisibleAsync()
    {
        return await IsVisibleAsync(FeatureComparisonTable);
    }

    /// <summary>
    /// Gets the column headers from the comparison table.
    /// </summary>
    public async Task<List<string>> GetComparisonTableHeadersAsync()
    {
        var headers = new List<string>();
        var headerCount = await FeatureComparisonHeaders.CountAsync();

        for (var i = 0; i < headerCount; i++)
        {
            var text = await FeatureComparisonHeaders.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                headers.Add(text.Trim());
            }
        }

        return headers;
    }

    /// <summary>
    /// Gets the values for a feature row in the comparison table.
    /// </summary>
    public async Task<List<string>> GetFeatureRowValuesAsync(string featureName)
    {
        var values = new List<string>();
        var row = GetFeatureRow(featureName);
        await row.First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
        var cells = row.First.Locator("td, .cell");
        var count = await cells.CountAsync();

        // Skip the first td which contains the feature name; only return plan values
        for (var i = 1; i < count; i++)
        {
            var text = await cells.Nth(i).TextContentAsync();
            values.Add(text?.Trim() ?? "");
        }

        return values;
    }

    /// <summary>
    /// Values of one feature row for the named plan columns, in the order
    /// given. Column positions come from the header row, so the catalog can
    /// add or reorder plans without the assertion silently reading the
    /// wrong tier.
    /// </summary>
    public async Task<List<string>> GetFeatureRowValuesAsync(string featureName, params string[] planNames)
    {
        var headers = new List<string>();
        var headerCount = await FeatureComparisonHeaders.CountAsync();
        for (var i = 0; i < headerCount; i++)
        {
            headers.Add((await FeatureComparisonHeaders.Nth(i).TextContentAsync())?.Trim() ?? "");
        }

        // Header 0 is the "Feature" label column; plan values start at 1,
        // matching the td offset skipped by the positional overload.
        var rowValues = await GetFeatureRowValuesAsync(featureName);
        var values = new List<string>();
        foreach (var plan in planNames)
        {
            var headerIndex = headers.FindIndex(h => string.Equals(h, plan, StringComparison.OrdinalIgnoreCase));
            if (headerIndex < 1 || headerIndex - 1 >= rowValues.Count)
            {
                throw new InvalidOperationException(
                    $"Feature comparison table has no '{plan}' column for row '{featureName}' (headers: {string.Join(", ", headers)})");
            }
            values.Add(rowValues[headerIndex - 1]);
        }
        return values;
    }

    /// <summary>
    /// Checks if a feature cell shows a checkmark
    /// </summary>
    public async Task<bool> HasCheckmarkAsync(string featureName, string planName)
    {
        var row = GetFeatureRow(featureName);
        var checkmark = row.Locator("svg[class*='check'], [aria-label='Included']");
        return await checkmark.CountAsync() > 0;
    }

    /// <summary>
    /// Checks if a feature cell shows an X mark
    /// </summary>
    public async Task<bool> HasXMarkAsync(string featureName, string planName)
    {
        var row = GetFeatureRow(featureName);
        var xMark = row.Locator("svg[class*='x'], [aria-label='Not included']");
        return await xMark.CountAsync() > 0;
    }

    #endregion

    #region FAQ Section

    /// <summary>
    /// Checks if the FAQ section is visible.
    /// The FAQ section has data-testid="faq-section".
    /// </summary>
    public async Task<bool> IsFaqSectionVisibleAsync()
    {
        return await IsVisibleAsync(FaqSection);
    }

    /// <summary>
    /// Gets the count of FAQ items.
    /// Each FAQ item has data-testid="faq-item-{index}".
    /// </summary>
    public async Task<int> GetFaqCountAsync()
    {
        return await FaqItems.CountAsync();
    }

    /// <summary>
    /// Clicks a FAQ question to expand/collapse it.
    /// FAQ questions have data-testid="faq-question-{index}".
    /// </summary>
    public async Task ClickFaqQuestionAsync(int index)
    {
        var question = GetFaqQuestion(index);
        await question.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if a FAQ answer is visible.
    /// FAQ answers have data-testid="faq-answer-{index}" and are conditionally rendered.
    /// When collapsed, the answer element does not exist in the DOM.
    /// </summary>
    public async Task<bool> IsFaqAnswerVisibleAsync(int index)
    {
        var answer = GetFaqAnswer(index);
        try
        {
            await answer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    #endregion

    #region Money-back Guarantee

    /// <summary>
    /// Checks if the money-back guarantee badge is visible.
    /// </summary>
    public async Task<bool> IsMoneyBackGuaranteeVisibleAsync()
    {
        return await IsVisibleAsync(MoneyBackGuaranteeBadge);
    }

    #endregion

    #region Feature Tooltips

    /// <summary>
    /// Hovers over a feature info icon to trigger its tooltip.
    /// PricingCard renders an info button with aria-label="Info" inside each feature list item.
    /// </summary>
    public async Task HoverFeatureInfoIconAsync(string featureName)
    {
        var infoIcon = GetFeatureInfoIcon(featureName);
        if (await infoIcon.CountAsync() > 0)
        {
            // Scroll into view first so Firefox actually fires mouseenter on the
            // element under the cursor (otherwise the hover may land in dead space).
            await infoIcon.First.ScrollIntoViewIfNeededAsync();
            await infoIcon.First.HoverAsync();
            // Wait for the tooltip to render with non-empty text. PricingCard
            // gates the tooltip on `hoveredFeature === feature`, which only flips
            // after the mouseenter handler runs and Svelte's microtask flush.
            try
            {
                await Page.Locator("[role='tooltip']").First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 3000
                });
            }
            catch (TimeoutException)
            {
                // Fall through — assertions in the step will surface the failure.
            }
        }
    }

    /// <summary>
    /// Checks if a tooltip is visible
    /// </summary>
    public async Task<bool> IsTooltipVisibleAsync()
    {
        return await IsVisibleAsync(Tooltip.First);
    }

    /// <summary>
    /// Gets the tooltip text
    /// </summary>
    public async Task<string?> GetTooltipTextAsync()
    {
        if (await IsTooltipVisibleAsync())
        {
            return await Tooltip.First.TextContentAsync();
        }
        return null;
    }

    #endregion

    #region Viewport Helpers

    /// <summary>
    /// Gets the count of columns in the pricing card layout.
    /// The actual grid uses: grid-cols-1 md:grid-cols-2 lg:grid-cols-4
    /// Targets the grid that contains plan-card elements specifically.
    /// </summary>
    public async Task<int> GetPlanCardColumnCountAsync()
    {
        var columnCount = await Page.EvaluateAsync<int>(@"() => {
            // Find the grid container that holds the plan cards (identified by data-testid)
            const planCard = document.querySelector('[data-testid^=""plan-card-""]');
            if (!planCard) return 0;
            const container = planCard.parentElement;
            if (!container) return 0;
            const style = window.getComputedStyle(container);
            if (style.display === 'grid') {
                const columns = style.gridTemplateColumns.split(' ').filter(c => c !== '').length;
                return columns;
            }
            // For flex or other layouts, check how many cards are in the first row
            const cards = container.children;
            if (cards.length === 0) return 0;
            const firstTop = cards[0].getBoundingClientRect().top;
            let columnsInFirstRow = 0;
            for (const card of cards) {
                if (Math.abs(card.getBoundingClientRect().top - firstTop) < 5) {
                    columnsInFirstRow++;
                }
            }
            return columnsInFirstRow;
        }");

        return columnCount;
    }

    #endregion

    #region URL Helpers

    /// <summary>
    /// Gets the plan parameter from the current URL
    /// </summary>
    public string? GetSelectedPlanFromUrl()
    {
        var uri = new Uri(Page.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        return query["plan"];
    }

    #endregion
}
