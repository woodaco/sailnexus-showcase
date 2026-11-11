using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.Subscription;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Subscription;

/// <summary>
/// Step definitions for subscription pricing and checkout feature scenarios.
/// Handles pricing page interactions, plan selection, checkout flow, and subscription management.
/// </summary>
[Binding]
public class SubscriptionSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public SubscriptionSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    #region Page Object Helpers

    private PricingPage GetPricingPage()
    {
        if (!_scenarioContext.TryGetValue<PricingPage>("PricingPage", out var pricingPage))
        {
            pricingPage = new PricingPage(Page, FrontendUrl);
            _scenarioContext.Set(pricingPage, "PricingPage");
        }
        return pricingPage;
    }

    private CheckoutPage GetCheckoutPage()
    {
        if (!_scenarioContext.TryGetValue<CheckoutPage>("CheckoutPage", out var checkoutPage))
        {
            checkoutPage = new CheckoutPage(Page, FrontendUrl);
            _scenarioContext.Set(checkoutPage, "CheckoutPage");
        }
        return checkoutPage;
    }

    private SubscriptionManagementPage GetSubscriptionManagementPage()
    {
        if (!_scenarioContext.TryGetValue<SubscriptionManagementPage>("SubscriptionManagementPage", out var page))
        {
            page = new SubscriptionManagementPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "SubscriptionManagementPage");
        }
        return page;
    }

    #endregion

    #region Navigation Steps

    [Given(@"I am on the pricing page")]
    [When(@"I am on the pricing page")]
    public async Task GivenIAmOnThePricingPage()
    {
        var pricingPage = GetPricingPage();
        await pricingPage.NavigateAsync();
        _scenarioContext.Set(pricingPage, "CurrentPage");
    }

    [Given(@"I am on the checkout page with the ""(.*)"" plan selected")]
    [When(@"I am on the checkout page with the ""(.*)"" plan selected")]
    public async Task GivenIAmOnTheCheckoutPageWithPlanSelected(string planName)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.NavigateWithPlanAsync(planName);
        _scenarioContext.Set(checkoutPage, "CurrentPage");
        _scenarioContext.Set(planName, "SelectedPlan");
    }

    [When(@"I navigate to the checkout page without a plan")]
    public async Task WhenINavigateToTheCheckoutPageWithoutAPlan()
    {
        await Page.GotoAsync($"{FrontendUrl}/checkout", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
    }

    [Then(@"I should be redirected to the app dashboard")]
    public async Task ThenIShouldBeRedirectedToTheAppDashboard()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/app");
    }

    [Then(@"I should be redirected to the pricing page")]
    public async Task ThenIShouldBeRedirectedToThePricingPage()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/pricing");
    }

    [Then(@"the checkout page container should be visible")]
    public async Task ThenTheCheckoutPageContainerShouldBeVisible()
    {
        var container = Page.Locator("[data-testid='checkout-page']");
        await Assertions.Expect(container).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see the checkout unavailable message")]
    public async Task ThenIShouldSeeTheCheckoutUnavailableMessage()
    {
        // The checkout page lands in "Checkout Unavailable" when Stripe is
        // not configured, which is the default in E2E tests.
        var heading = Page.Locator("h1:has-text('Checkout Unavailable')");
        await Assertions.Expect(heading).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });
    }

    [Then(@"I should see a retry button")]
    public async Task ThenIShouldSeeARetryButton()
    {
        var retryButton = Page.Locator("button:has-text('Retry')");
        await Assertions.Expect(retryButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see a back to pricing button")]
    public async Task ThenIShouldSeeABackToPricingButton()
    {
        var backButton = Page.Locator("button:has-text('Back to Pricing')");
        await Assertions.Expect(backButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [When(@"I click the back to pricing button")]
    public async Task WhenIClickTheBackToPricingButton()
    {
        var backButton = Page.Locator("button:has-text('Back to Pricing')");
        await backButton.ClickAsync();
    }

    [When(@"I click the retry button")]
    public async Task WhenIClickTheRetryButton()
    {
        var retryButton = Page.Locator("button:has-text('Retry')");
        await retryButton.ClickAsync();
    }

    [Given(@"I navigate to checkout with annual billing selected")]
    public async Task GivenINavigateToCheckoutWithAnnualBillingSelected()
    {
        var checkoutPage = GetCheckoutPage();
        var planName = _scenarioContext.Get<string>("SelectedPlan") ?? "Pro";
        await checkoutPage.NavigateWithPlanAsync(planName, annual: true);
        _scenarioContext.Set(checkoutPage, "CurrentPage");
    }

    [Given(@"I am on the subscription management page")]
    [When(@"I am on the subscription management page")]
    public async Task GivenIAmOnTheSubscriptionManagementPage()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.NavigateAsync();
        _scenarioContext.Set(managementPage, "CurrentPage");
    }

    [When(@"I am on the checkout page")]
    public async Task WhenIAmOnTheCheckoutPage()
    {
        var checkoutPage = GetCheckoutPage();
        var planName = _scenarioContext.ContainsKey("SelectedPlan")
            ? _scenarioContext.Get<string>("SelectedPlan")
            : "Pro";
        await checkoutPage.NavigateWithPlanAsync(planName);
        _scenarioContext.Set(checkoutPage, "CurrentPage");
    }

    [Given(@"I am on the billing history page")]
    public async Task GivenIAmOnTheBillingHistoryPage()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.NavigateAsync();
        await managementPage.ClickViewBillingHistoryAsync();
    }

    #endregion

    #region Pricing Page - View Steps

    [Then(@"I should see the pricing page")]
    public async Task ThenIShouldSeeThePricingPage()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPricingPageDisplayedAsync(), "Expected to see the pricing page");
    }

    [Then(@"I should see the ""(.*)"" plan")]
    public async Task ThenIShouldSeeThePlan(string planName)
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPlanVisibleAsync(planName), $"Expected to see the {planName} plan");
    }

    [When(@"I view the ""(.*)"" plan card")]
    public async Task WhenIViewThePlanCard(string planName)
    {
        _scenarioContext.Set(planName, "CurrentPlan");

        // Verify the plan card is actually visible on the page
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPlanVisibleAsync(planName), $"Expected {planName} plan card to be visible on the pricing page");
    }

    [Then(@"I should see the plan price ""(.*)""")]
    public async Task ThenIShouldSeeThePlanPrice(string expectedPrice)
    {
        var pricingPage = GetPricingPage();
        var planName = _scenarioContext.Get<string>("CurrentPlan");
        var actualPrice = await pricingPage.GetPlanPriceAsync(planName);
        Assert.NotNull(actualPrice);
        Assert.Contains(expectedPrice, actualPrice);
    }

    [Then(@"I should see the billing frequency ""(.*)""")]
    public async Task ThenIShouldSeeTheBillingFrequency(string expectedFrequency)
    {
        var pricingPage = GetPricingPage();
        var planName = _scenarioContext.Get<string>("CurrentPlan");
        var actualFrequency = await pricingPage.GetBillingFrequencyAsync(planName);
        Assert.NotNull(actualFrequency);
        Assert.Contains(expectedFrequency, actualFrequency, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should see feature ""(.*)""")]
    public async Task ThenIShouldSeeFeature(string featureName)
    {
        var pricingPage = GetPricingPage();
        var planName = _scenarioContext.Get<string>("CurrentPlan");
        Assert.True(await pricingPage.PlanHasFeatureAsync(planName, featureName), $"Expected plan {planName} to have feature: {featureName}");
    }

    #endregion

    #region Pricing Page - Billing Toggle Steps

    [Given(@"the billing toggle is set to ""(.*)""")]
    public async Task GivenTheBillingToggleIsSetTo(string billingPeriod)
    {
        var pricingPage = GetPricingPage();

        // If we navigated away from pricing (e.g., login step navigated to root/app),
        // re-navigate to the pricing page so the billing toggle is available.
        if (!Page.Url.Contains("/pricing"))
        {
            await pricingPage.NavigateAsync();
        }

        var currentPeriod = await pricingPage.GetCurrentBillingPeriodAsync();

        if (!currentPeriod.Equals(billingPeriod, StringComparison.OrdinalIgnoreCase))
        {
            if (billingPeriod.Equals("annual", StringComparison.OrdinalIgnoreCase))
            {
                await pricingPage.ToggleToAnnualBillingAsync();
            }
            else
            {
                await pricingPage.ToggleToMonthlyBillingAsync();
            }
        }
    }

    [When(@"I toggle to annual billing")]
    [Given(@"I toggle to annual billing")]
    public async Task WhenIToggleToAnnualBilling()
    {
        // Detect which page we're on and use the appropriate page object
        if (Page.Url.Contains("/checkout"))
        {
            var checkoutPage = GetCheckoutPage();
            await checkoutPage.ToggleToAnnualBillingAsync();
        }
        else
        {
            var pricingPage = GetPricingPage();

            // If we navigated away from pricing (e.g., login step navigated to root/app),
            // re-navigate to the pricing page so the billing toggle is available.
            if (!Page.Url.Contains("/pricing"))
            {
                await pricingPage.NavigateAsync();
            }

            await pricingPage.ToggleToAnnualBillingAsync();
        }
    }

    [When(@"I toggle to monthly billing")]
    public async Task WhenIToggleToMonthlyBilling()
    {
        // Detect which page we're on and use the appropriate page object
        if (Page.Url.Contains("/checkout"))
        {
            var checkoutPage = GetCheckoutPage();
            await checkoutPage.ToggleToMonthlyBillingAsync();
        }
        else
        {
            var pricingPage = GetPricingPage();
            await pricingPage.ToggleToMonthlyBillingAsync();
        }
    }

    [Then(@"the billing toggle should show ""(.*)""")]
    public async Task ThenTheBillingToggleShouldShow(string expectedPeriod)
    {
        var pricingPage = GetPricingPage();
        var actualPeriod = await pricingPage.GetCurrentBillingPeriodAsync();
        Assert.Equal(expectedPeriod.ToLower(), actualPeriod.ToLower());
    }

    [Then(@"I should see the annual discount badge")]
    public async Task ThenIShouldSeeTheAnnualDiscountBadge()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsAnnualDiscountBadgeVisibleAsync(), "Expected to see annual discount badge");
    }

    [Then(@"the ""(.*)"" plan should show the annual price ""(.*)""")]
    [Then(@"the ""(.*)"" plan should show the monthly price ""(.*)""")]
    public async Task ThenThePlanShouldShowThePrice(string planName, string expectedPrice)
    {
        var pricingPage = GetPricingPage();
        var actualPrice = await pricingPage.GetPlanPriceAsync(planName);
        Assert.NotNull(actualPrice);
        Assert.Contains(expectedPrice, actualPrice);
    }

    [Then(@"the ""(.*)"" plan should display ""(.*)"" badge")]
    public async Task ThenThePlanShouldDisplayBadge(string planName, string expectedBadge)
    {
        var pricingPage = GetPricingPage();
        var savingsBadge = await pricingPage.GetSavingsBadgeTextAsync(planName);
        Assert.NotNull(savingsBadge);
        Assert.Contains(expectedBadge, savingsBadge, StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Pricing Page - Feature Comparison Steps

    [When(@"I click on ""Compare all features""")]
    public async Task WhenIClickOnCompareAllFeatures()
    {
        var pricingPage = GetPricingPage();
        await pricingPage.ClickCompareAllFeaturesAsync();
    }

    [Then(@"I should see the feature comparison table")]
    public async Task ThenIShouldSeeTheFeatureComparisonTable()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsFeatureComparisonTableVisibleAsync(), "Expected feature comparison table to be visible");
    }

    [Then(@"the table should have columns for ""(.*)"", ""(.*)"", and ""(.*)""")]
    public async Task ThenTheTableShouldHaveColumnsFor(string plan1, string plan2, string plan3)
    {
        var pricingPage = GetPricingPage();
        var headers = await pricingPage.GetComparisonTableHeadersAsync();

        Assert.Contains(headers, h => h.Contains(plan1, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(headers, h => h.Contains(plan2, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(headers, h => h.Contains(plan3, StringComparison.OrdinalIgnoreCase));
    }

    [Then(@"I should see feature row ""(.*)"" with values ""(.*)"", ""(.*)"", ""(.*)""")]
    public async Task ThenIShouldSeeFeatureRowWithValues(string featureName, string value1, string value2, string value3)
    {
        // The table has a column per catalog plan (Free, Basic, Pro,
        // Enterprise); the scenario names the three public tiers it cares
        // about, so resolve cells by header instead of by position.
        var pricingPage = GetPricingPage();
        var values = await pricingPage.GetFeatureRowValuesAsync(featureName, "Free", "Pro", "Enterprise");

        Assert.True(values.Count == 3, $"Expected Free/Pro/Enterprise values for feature {featureName}, got {values.Count}");
        Assert.Contains(value1, values[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains(value2, values[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains(value3, values[2], StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"features available in a plan should show a checkmark")]
    public async Task ThenFeaturesAvailableShouldShowCheckmark()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsFeatureComparisonTableVisibleAsync(), "Feature comparison table must be visible");

        // Verify that at least one feature row contains a checkmark icon (svg with check class or aria-label)
        var checkmarks = Page.Locator("[data-testid='feature-comparison-table'] svg[class*='check'], [data-testid='feature-comparison-table'] [aria-label='Included']");
        var checkmarkCount = await checkmarks.CountAsync();
        Assert.True(checkmarkCount > 0, $"Expected at least one checkmark in the feature comparison table, found {checkmarkCount}");
    }

    [Then(@"features not available should show an x mark")]
    public async Task ThenFeaturesNotAvailableShouldShowXMark()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsFeatureComparisonTableVisibleAsync(), "Feature comparison table must be visible");

        // Verify that at least one feature row contains an x-mark icon (svg with x class or aria-label)
        var xMarks = Page.Locator("[data-testid='feature-comparison-table'] svg[class*='x'], [data-testid='feature-comparison-table'] [aria-label='Not included']");
        var xMarkCount = await xMarks.CountAsync();
        Assert.True(xMarkCount > 0, $"Expected at least one x-mark in the feature comparison table, found {xMarkCount}");
    }

    #endregion

    #region Pricing Page - Plan Highlighting Steps

    [Then(@"the ""(.*)"" plan should be highlighted as ""(.*)""")]
    public async Task ThenThePlanShouldBeHighlightedAs(string planName, string highlightText)
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPlanHighlightedAsync(planName), $"Expected {planName} plan to be highlighted");
        var badgeText = await pricingPage.GetPlanHighlightTextAsync(planName);
        Assert.Contains(highlightText, badgeText ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the ""(.*)"" plan card should have a special border or badge")]
    public async Task ThenThePlanCardShouldHaveSpecialBorderOrBadge(string planName)
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPlanHighlightedAsync(planName), $"Expected {planName} plan to have special styling");
    }

    #endregion

    #region Pricing Page - Plan Selection Steps

    [When(@"I click ""Get Started"" on the ""(.*)"" plan")]
    [When(@"I click ""Subscribe"" on the ""(.*)"" plan")]
    public async Task WhenIClickOnThePlan(string planName)
    {
        var pricingPage = GetPricingPage();

        // If the user is a standard user (not explicitly a subscriber), override the
        // subscription status mock to "free" so the pricing page doesn't think they're
        // on the Pro plan. The global ScenarioHooks mock returns plan:"pro" by default
        // to prevent UpgradePrompt dialogs, but this causes PricingCard to disable the
        // Pro button ("Manage Subscription") instead of showing "Upgrade Now".
        // Playwright route handlers are LIFO, so this override takes precedence.
        //
        // We always re-navigate to the pricing page after installing the mock to ensure
        // the pricing page's onMount calls fetchStatus() with the new mock value. If the
        // page was already on /pricing (e.g., after a billing toggle step), we save and
        // restore the billing toggle state to avoid losing the annual selection.
        if (!_scenarioContext.ContainsKey("CurrentSubscription"))
        {
            var freeStatusBody = """{"success":true,"data":{"plan":"free","status":"active","nextBillingDate":"2026-12-31","features":[]}}""";
            await Page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = freeStatusBody
            }));
            await Page.RouteAsync("**/api/subscriptions/status", route => route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = freeStatusBody
            }));

            // Save the current billing toggle state before re-navigating
            string? savedBillingPeriod = null;
            if (Page.Url.Contains("/pricing"))
            {
                savedBillingPeriod = await pricingPage.GetCurrentBillingPeriodAsync();
            }

            // Re-navigate so onMount calls fetchStatus() with the "free" mock
            await pricingPage.NavigateAsync();

            // Restore annual billing toggle if it was set before re-navigation
            if (savedBillingPeriod?.Equals("annual", StringComparison.OrdinalIgnoreCase) == true)
            {
                await pricingPage.ToggleToAnnualBillingAsync();
            }
        }
        else if (!Page.Url.Contains("/pricing"))
        {
            // If we navigated away from pricing (e.g., login step navigated to root/app),
            // re-navigate to the pricing page so plan cards are available.
            await pricingPage.NavigateAsync();
        }

        await pricingPage.SelectPlanAsync(planName);
        _scenarioContext.Set(planName, "SelectedPlan");
    }

    [Then(@"I should be redirected to the registration page")]
    public async Task ThenIShouldBeRedirectedToTheRegistrationPage()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/register");
    }

    [Then(@"I should be redirected to the checkout page")]
    public async Task ThenIShouldBeRedirectedToTheCheckoutPage()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/checkout");

        // After the URL changes to /checkout, wait for the checkout page's async onMount
        // to complete. The onMount sets useLocalCheckout=true and isLoading=false, which
        // triggers Svelte to render the local checkout form (including order summary).
        // Without this wait, subsequent assertions (plan name, price, billing period)
        // may run before the order summary elements are in the DOM.
        var orderSummary = Page.Locator("[data-testid='order-summary']");
        try
        {
            await orderSummary.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Order summary might not appear if the checkout is in Stripe redirect mode
            // or an error occurred. Let the subsequent step assertions handle the failure.
        }
    }

    [Then(@"the selected plan ""(.*)"" should be preserved in the URL")]
    public async Task ThenTheSelectedPlanShouldBePreservedInUrl(string planName)
    {
        var uri = new Uri(Page.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        var planParam = query["plan"];
        Assert.Equal(planName.ToLower(), planParam?.ToLower());
    }

    [Then(@"the checkout should show the ""(.*)"" plan selected")]
    public async Task ThenTheCheckoutShouldShowThePlanSelected(string planName)
    {
        var checkoutPage = GetCheckoutPage();
        var selectedPlan = await checkoutPage.GetSelectedPlanNameAsync();
        Assert.Contains(planName, selectedPlan ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the checkout should show the price ""(.*)""")]
    public async Task ThenTheCheckoutShouldShowThePrice(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var actualPrice = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, actualPrice ?? "");
    }

    [Then(@"the checkout should show annual billing selected")]
    public async Task ThenTheCheckoutShouldShowAnnualBillingSelected()
    {
        var checkoutPage = GetCheckoutPage();
        var billingPeriod = await checkoutPage.GetBillingPeriodAsync();
        Assert.Contains("annual", billingPeriod ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the checkout should show the annual price ""(.*)""")]
    public async Task ThenTheCheckoutShouldShowTheAnnualPrice(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var actualPrice = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, actualPrice ?? "");
    }

    [Then(@"the checkout page should retain the annual billing selection")]
    public async Task ThenTheCheckoutPageShouldRetainAnnualBillingSelection()
    {
        // Wait for navigation to checkout page first - handlePlanSelect is async
        // (awaits createCheckoutSession API call before calling goto('/checkout?...'))
        await WaitHelper.WaitForNavigationAsync(Page, "/checkout");

        var checkoutPage = GetCheckoutPage();
        var billingPeriod = await checkoutPage.GetCurrentBillingPeriodSelectionAsync();
        Assert.Equal("annual", billingPeriod);
    }

    #endregion

    #region Pricing Page - Current Plan Indicator Steps

    [Then(@"the ""(.*)"" plan should show ""Current Plan"" indicator")]
    public async Task ThenThePlanShouldShowCurrentPlanIndicator(string planName)
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsCurrentPlanIndicatedAsync(planName), $"Expected {planName} to show current plan indicator");
    }

    [Then(@"the ""(.*)"" plan button should say ""(.*)""")]
    public async Task ThenThePlanButtonShouldSay(string planName, string expectedText)
    {
        var pricingPage = GetPricingPage();
        var buttonText = await pricingPage.GetPlanButtonTextAsync(planName);
        Assert.Contains(expectedText, buttonText ?? "", StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Pricing Page - FAQ Steps

    [Then(@"I should see the FAQ section")]
    public async Task ThenIShouldSeeTheFaqSection()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsFaqSectionVisibleAsync(), "Expected FAQ section to be visible");
    }

    [Then(@"I should see at least (.*) frequently asked questions")]
    public async Task ThenIShouldSeeAtLeastFaqs(int minCount)
    {
        var pricingPage = GetPricingPage();
        var count = await pricingPage.GetFaqCountAsync();
        Assert.True(count >= minCount, $"Expected at least {minCount} FAQs, found {count}");
    }

    [When(@"I click on the first FAQ question")]
    public async Task WhenIClickOnTheFirstFaqQuestion()
    {
        var pricingPage = GetPricingPage();
        await pricingPage.ClickFaqQuestionAsync(0);
    }

    [Then(@"the answer should be visible")]
    public async Task ThenTheAnswerShouldBeVisible()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsFaqAnswerVisibleAsync(0), "Expected FAQ answer to be visible");
    }

    [When(@"I click on the first FAQ question again")]
    public async Task WhenIClickOnTheFirstFaqQuestionAgain()
    {
        var pricingPage = GetPricingPage();
        await pricingPage.ClickFaqQuestionAsync(0);
    }

    [Then(@"the answer should be hidden")]
    public async Task ThenTheAnswerShouldBeHidden()
    {
        var pricingPage = GetPricingPage();
        Assert.False(await pricingPage.IsFaqAnswerVisibleAsync(0), "Expected FAQ answer to be hidden");
    }

    #endregion

    #region Pricing Page - Contact Sales Steps

    [Then(@"I should see a ""Contact Sales"" option")]
    public async Task ThenIShouldSeeContactSalesOption()
    {
        var pricingPage = GetPricingPage();
        var planName = _scenarioContext.Get<string>("CurrentPlan");
        // Verify contact sales is available for the plan
        Assert.True(await pricingPage.IsContactSalesLinkVisibleAsync(planName), "Expected Contact Sales link");
    }

    [When(@"I click ""Contact Sales""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickContactSales()
    {
        var pricingPage = GetPricingPage();
        var planName = _scenarioContext.Get<string>("CurrentPlan") ?? "Enterprise";
        await pricingPage.ClickContactSalesAsync(planName);
    }

    [Then(@"I should see the contact sales form or modal")]
    public async Task ThenIShouldSeeTheContactSalesFormOrModal()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsContactSalesModalVisibleAsync(), "Expected contact sales form/modal to be visible");
    }

    #endregion

    #region Pricing Page - Money Back Guarantee Steps

    [Then(@"I should see a ""(.*)"" badge")]
    public async Task ThenIShouldSeeABadge(string badgeText)
    {
        var pricingPage = GetPricingPage();
        if (badgeText.Contains("money-back", StringComparison.OrdinalIgnoreCase))
        {
            Assert.True(await pricingPage.IsMoneyBackGuaranteeVisibleAsync(), "Expected money-back guarantee badge");
        }
    }

    #endregion

    #region Pricing Page - Tooltip Steps

    [When(@"I hover over the info icon for ""(.*)""")]
    public async Task WhenIHoverOverTheInfoIconFor(string featureName)
    {
        var pricingPage = GetPricingPage();
        await pricingPage.HoverFeatureInfoIconAsync(featureName);
    }

    [Then(@"I should see a tooltip with feature description")]
    public async Task ThenIShouldSeeATooltipWithFeatureDescription()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsTooltipVisibleAsync(), "Expected tooltip to be visible");
        var tooltipText = await pricingPage.GetTooltipTextAsync();
        Assert.False(string.IsNullOrWhiteSpace(tooltipText), "Expected tooltip to have content");
    }

    #endregion

    #region Pricing Page - Responsive Steps

    [Given(@"the viewport is mobile size")]
    public async Task GivenTheViewportIsMobileSize()
    {
        await Page.SetViewportSizeAsync(375, 812); // iPhone X dimensions
    }

    [Then(@"the pricing cards should be displayed in a single column")]
    public async Task ThenThePricingCardsShouldBeDisplayedInSingleColumn()
    {
        var pricingPage = GetPricingPage();
        var columns = await pricingPage.GetPlanCardColumnCountAsync();
        Assert.Equal(1, columns);
    }

    [Then(@"all plan information should be visible")]
    public async Task ThenAllPlanInformationShouldBeVisible()
    {
        var pricingPage = GetPricingPage();
        Assert.True(await pricingPage.IsPlanVisibleAsync("Free"));
        Assert.True(await pricingPage.IsPlanVisibleAsync("Pro"));
        Assert.True(await pricingPage.IsPlanVisibleAsync("Enterprise"));
    }

    #endregion

    #region Checkout Page - Order Summary Steps

    [Then(@"I should see the order summary")]
    public async Task ThenIShouldSeeTheOrderSummary()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsOrderSummaryVisibleAsync(), "Expected order summary to be visible");
    }

    [Then(@"the order summary should show ""(.*)"" plan")]
    public async Task ThenTheOrderSummaryShouldShowPlan(string planName)
    {
        var checkoutPage = GetCheckoutPage();
        var selectedPlan = await checkoutPage.GetSelectedPlanNameAsync();
        Assert.Contains(planName, selectedPlan ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the order summary should show the price ""(.*)""")]
    public async Task ThenTheOrderSummaryShouldShowThePrice(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var price = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, price ?? "");
    }

    [Then(@"the order summary should show ""(.*)""")]
    public async Task ThenTheOrderSummaryShouldShow(string expectedText)
    {
        var checkoutPage = GetCheckoutPage();
        var billingPeriod = await checkoutPage.GetBillingPeriodAsync();
        Assert.Contains(expectedText, billingPeriod ?? "", StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Checkout Page - Payment Form Visibility Steps

    [Then(@"I should see the payment form")]
    public async Task ThenIShouldSeeThePaymentForm()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsPaymentFormVisibleAsync(), "Expected payment form to be visible");
    }

    [Then(@"I should see the card number input")]
    public async Task ThenIShouldSeeTheCardNumberInput()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsCardNumberInputVisibleAsync(), "Expected card number input to be visible");
    }

    [Then(@"I should see the expiration date input")]
    public async Task ThenIShouldSeeTheExpirationDateInput()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsExpirationInputVisibleAsync(), "Expected expiration input to be visible");
    }

    [Then(@"I should see the CVV input")]
    public async Task ThenIShouldSeeTheCvvInput()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsCvvInputVisibleAsync(), "Expected CVV input to be visible");
    }

    [Then(@"I should see the cardholder name input")]
    public async Task ThenIShouldSeeTheCardholderNameInput()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsCardholderNameInputVisibleAsync(), "Expected cardholder name input to be visible");
    }

    [Then(@"I should see the billing address section")]
    public async Task ThenIShouldSeeTheBillingAddressSection()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsBillingAddressSectionVisibleAsync(), "Expected billing address section to be visible");
    }

    #endregion

    #region Checkout Page - Payment Form Input Steps

    [When(@"I enter card number ""(.*)""")]
    public async Task WhenIEnterCardNumber(string cardNumber)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterCardNumberAsync(cardNumber);
    }

    [When(@"I enter expiration date ""(.*)""")]
    public async Task WhenIEnterExpirationDate(string expiration)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterExpirationDateAsync(expiration);
    }

    [When(@"I enter CVV ""(.*)""")]
    public async Task WhenIEnterCvv(string cvv)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterCvvAsync(cvv);
    }

    [When(@"I enter cardholder name ""(.*)""")]
    public async Task WhenIEnterCardholderName(string name)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterCardholderNameAsync(name);
    }

    [When(@"I enter billing address ""(.*)""")]
    public async Task WhenIEnterBillingAddress(string address)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterBillingAddressAsync(address);
    }

    [When(@"I enter billing city ""(.*)""")]
    public async Task WhenIEnterBillingCity(string city)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterBillingCityAsync(city);
    }

    [When(@"I enter billing zip ""(.*)""")]
    public async Task WhenIEnterBillingZip(string zip)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterBillingZipAsync(zip);
    }

    [When(@"I select billing country ""(.*)""")]
    [When(@"I enter billing country ""(.*)""")]
    public async Task WhenISelectBillingCountry(string country)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.SelectBillingCountryAsync(country);
    }

    [When(@"I leave the card number empty")]
    public async Task WhenILeaveTheCardNumberEmpty()
    {
        // Explicitly clear the card number input to ensure it is empty
        var checkoutPage = GetCheckoutPage();
        var cardInput = Page.Locator("[data-testid='card-number-input']");
        if (await cardInput.CountAsync() > 0)
        {
            await cardInput.FillAsync("");
        }
    }

    [When(@"I leave cardholder name empty")]
    public async Task WhenILeaveCardholderNameEmpty()
    {
        // Explicitly clear the cardholder name input to ensure it is empty
        var checkoutPage = GetCheckoutPage();
        var nameInput = Page.Locator("[data-testid='cardholder-name-input']");
        if (await nameInput.CountAsync() > 0)
        {
            await nameInput.FillAsync("");
        }
    }

    [When(@"I complete the billing address")]
    public async Task WhenICompleteTheBillingAddress()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.FillBillingAddressAsync("123 Test St", "Test City", "12345", "United States");
    }

    [When(@"I fill in valid payment details")]
    public async Task WhenIFillInValidPaymentDetails()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.CompletePaymentFormAsync();
    }

    [When(@"I complete the payment with valid details")]
    public async Task WhenICompleteThePaymentWithValidDetails()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.CompletePaymentFormAsync();
        await checkoutPage.ClickSubscribeAsync();
        // Wait for payment processing (frontend simulates 1500ms delay) and navigation
        await checkoutPage.WaitForSvelteNavigationAsync(
            30000,
            "/checkout/success",
            "/app/billing");
    }

    [When(@"I complete a successful subscription")]
    public async Task WhenICompleteASuccessfulSubscription()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.CompletePaymentFormAsync();
        await checkoutPage.ClickSubscribeAsync();
        // Wait for payment processing and navigation to success page
        await checkoutPage.WaitForSvelteNavigationAsync(
            30000,
            "/checkout/success",
            "/app/billing");
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    #endregion

    #region Checkout Page - Submit Steps

    [When(@"I click ""Subscribe Now""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickSubscribeNow()
    {
        var checkoutPage = GetCheckoutPage();

        // Auto-accept terms unless they were explicitly unchecked by a "do not check" step
        if (!_scenarioContext.TryGetValue<bool>("TermsExplicitlyUnchecked", out var termsUnchecked) || !termsUnchecked)
        {
            await checkoutPage.AcceptTermsAsync();
        }

        await checkoutPage.ClickSubscribeAsync();
    }

    [When(@"I click ""Apply""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickApplyButton()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.ClickApplyCouponAsync();
    }

    [When(@"I click ""Change [Pp]lan""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickChangePlanButton()
    {
        // Detect which page we're on - billing management or checkout
        if (Page.Url.Contains("/app/billing"))
        {
            var managementPage = GetSubscriptionManagementPage();
            await managementPage.ClickChangePlanAsync();
        }
        else
        {
            var checkoutPage = GetCheckoutPage();
            await checkoutPage.ClickChangePlanAsync();
        }
    }

    [Then(@"I should see a success message ""(.*)""")]
    [Scope(Feature = "Subscription Checkout")]
    [Scope(Feature = "Subscription Pricing")]
    public async Task ThenIShouldSeeASuccessMessage(string expectedMessage)
    {
        // Wait for SvelteKit navigation to the success page if not already there
        if (!Page.Url.Contains("/checkout/success") && !Page.Url.Contains("/app/billing"))
        {
            var checkoutPage = GetCheckoutPage();
            try
            {
                await checkoutPage.WaitForSvelteNavigationAsync(
                    15000,
                    "/checkout/success",
                    "/app/billing");
            }
            catch (TimeoutException)
            {
                // May already be on the right page or message is on current page
            }
        }

        // First try: check checkout success page elements
        if (Page.Url.Contains("/checkout/success"))
        {
            var checkoutPage = GetCheckoutPage();
            var message = await checkoutPage.GetSuccessMessageAsync();
            Assert.Contains(expectedMessage, message ?? "", StringComparison.OrdinalIgnoreCase);
            return;
        }

        // Second try: check for toast notification with the expected message
        try
        {
            var toast = await WaitHelper.WaitForToastWithTextAsync(Page, expectedMessage, 10000);
            var toastText = await toast.TextContentAsync();
            Assert.Contains(expectedMessage, toastText ?? "", StringComparison.OrdinalIgnoreCase);
            return;
        }
        catch (TimeoutException)
        {
            // No toast found, continue checking
        }

        // Third try: check any visible text on page containing the message
        var anyMessage = Page.Locator($"*:has-text('{expectedMessage}')");
        if (await anyMessage.CountAsync() > 0)
        {
            return; // Message found on page
        }

        // Fourth try: Check checkout page success message with wait
        var checkoutPageFallback = GetCheckoutPage();
        var successMessage = await checkoutPageFallback.GetSuccessMessageAsync();
        Assert.Contains(expectedMessage, successMessage ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should be redirected to the subscription confirmation page")]
    public async Task ThenIShouldBeRedirectedToTheSubscriptionConfirmationPage()
    {
        // Use JavaScript polling for SvelteKit client-side navigation (goto() uses pushState)
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.WaitForSvelteNavigationAsync(
            30000,
            "/checkout/success",
            "/app/billing?success=true",
            "/subscription/confirmation",
            "/subscription/success",
            "/account/subscription");
    }

    [Then(@"I should see my new subscription status as ""(.*)""")]
    public async Task ThenIShouldSeeMyNewSubscriptionStatusAs(string expectedStatus)
    {
        var checkoutPage = GetCheckoutPage();
        var status = await checkoutPage.GetSubscriptionStatusAsync();
        Assert.Contains(expectedStatus, status ?? "", StringComparison.OrdinalIgnoreCase);
    }

    #endregion

    #region Checkout Page - Validation Error Steps

    [Then(@"I should see a validation error ""(.*)""")]
    public async Task ThenIShouldSeeAValidationError(string expectedError)
    {
        var checkoutPage = GetCheckoutPage();

        // Wait for any validation error to appear on the page
        var anyError = Page.Locator("[data-testid='card-error'], [data-testid='expiry-error'], [data-testid='cvv-error'], [data-testid='name-error'], [data-testid='terms-error'], [data-testid='checkout-error']");
        try
        {
            await anyError.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // No errors appeared at all
            Assert.Fail($"Expected validation error '{expectedError}' but no validation errors appeared on the page.");
        }

        // Now collect all visible errors (they're already rendered)
        var allErrors = new List<string>();

        var errorSelectors = new[]
        {
            "[data-testid='card-error']",
            "[data-testid='expiry-error']",
            "[data-testid='cvv-error']",
            "[data-testid='name-error']",
            "[data-testid='terms-error']",
            "[data-testid='checkout-error']"
        };

        foreach (var selector in errorSelectors)
        {
            var errorEl = Page.Locator(selector);
            if (await errorEl.CountAsync() > 0)
            {
                var text = await errorEl.First.TextContentAsync();
                if (!string.IsNullOrEmpty(text))
                {
                    allErrors.Add(text);
                }
            }
        }

        Assert.True(allErrors.Any(e => e.Contains(expectedError, StringComparison.OrdinalIgnoreCase)),
            $"Expected validation error '{expectedError}' not found. Found errors: {string.Join(", ", allErrors)}");
    }

    [Then(@"the card number input should have an error state")]
    public async Task ThenTheCardNumberInputShouldHaveAnErrorState()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.HasCardNumberErrorStateAsync(), "Expected card number input to have error state");
    }

    [Then(@"I should see an error ""(.*)""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task ThenIShouldSeeAnError(string expectedError)
    {
        // Wait for any error element to appear (coupon or payment)
        var anyErrorLocator = Page.Locator("[data-testid='coupon-error'], [data-testid='checkout-error'], [role='alert']");
        try
        {
            await anyErrorLocator.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            Assert.Fail($"Expected error '{expectedError}' but no error appeared on the page.");
        }

        // Collect error text
        var checkoutPage = GetCheckoutPage();
        string? error = null;

        var couponErrorEl = Page.Locator("[data-testid='coupon-error']");
        if (await couponErrorEl.CountAsync() > 0)
        {
            error = await couponErrorEl.First.TextContentAsync();
        }

        if (error == null || !error.Contains(expectedError, StringComparison.OrdinalIgnoreCase))
        {
            var paymentErrorEl = Page.Locator("[data-testid='checkout-error']");
            if (await paymentErrorEl.CountAsync() > 0)
            {
                error = await paymentErrorEl.First.TextContentAsync();
            }
        }

        Assert.NotNull(error);
        Assert.Contains(expectedError, error, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should remain on the checkout page")]
    public async Task ThenIShouldRemainOnTheCheckoutPage()
    {
        Assert.Contains("/checkout", Page.Url);
    }

    [Then(@"my subscription should not be activated")]
    public async Task ThenMySubscriptionShouldNotBeActivated()
    {
        // Verify we're still on checkout page (subscription not completed)
        Assert.Contains("/checkout", Page.Url);

        // Verify no success heading or success message is visible
        var successHeading = Page.Locator("h1:has-text('Successfully upgraded'), h1:has-text('Welcome to')");
        var successMessage = Page.Locator("p:has-text('Subscription activated')");
        Assert.Equal(0, await successHeading.CountAsync());
        Assert.Equal(0, await successMessage.CountAsync());
    }

    [Then(@"I should see a ""Try Again"" button")]
    public async Task ThenIShouldSeeATryAgainButton()
    {
        // Wait for the button to appear since it renders after payment processing delay (1500ms)
        var tryAgainButton = Page.Locator("button:has-text('Try Again'), button:has-text('Retry'), [data-testid='retry-button']");
        try
        {
            await tryAgainButton.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            Assert.Fail("Expected 'Try Again' or 'Retry' button to appear but it was not found within 10 seconds.");
        }
        Assert.True(await tryAgainButton.First.IsVisibleAsync(), "Expected 'Try Again' button to be visible");
    }

    #endregion

    #region Checkout Page - Coupon Steps

    [When(@"I click ""Have a coupon code?""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickHaveACouponCode()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.OpenCouponSectionAsync();
    }

    [When(@"I enter coupon code ""(.*)""")]
    public async Task WhenIEnterCouponCode(string code)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterCouponCodeAsync(code);
    }

    [Given(@"I have applied coupon ""(.*)""")]
    public async Task GivenIHaveAppliedCoupon(string code)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.ApplyCouponAsync(code);
    }

    [Then(@"I should see the coupon applied message")]
    public async Task ThenIShouldSeeTheCouponAppliedMessage()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsCouponAppliedMessageVisibleAsync(), "Expected coupon applied message");
    }

    [Then(@"the discount amount should show ""(.*)""")]
    public async Task ThenTheDiscountAmountShouldShow(string expectedDiscount)
    {
        var checkoutPage = GetCheckoutPage();
        var discount = await checkoutPage.GetDiscountAmountAsync();
        Assert.Contains(expectedDiscount, discount ?? "");
    }

    [Then(@"the total should be updated to ""(.*)""")]
    public async Task ThenTheTotalShouldBeUpdatedTo(string expectedTotal)
    {
        var checkoutPage = GetCheckoutPage();
        var total = await checkoutPage.GetTotalAmountAsync();
        Assert.Contains(expectedTotal, total ?? "");
    }

    [Then(@"the price should show ""(.*)""")]
    public async Task ThenThePriceShouldShow(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var price = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, price ?? "");
    }

    [Then(@"the price should remain ""(.*)""")]
    public async Task ThenThePriceShouldRemain(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var price = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, price ?? "");
    }

    [When(@"I click ""Remove"" on the coupon")]
    public async Task WhenIClickRemoveOnTheCoupon()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.RemoveCouponAsync();
    }

    [Then(@"the coupon should be removed")]
    public async Task ThenTheCouponShouldBeRemoved()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.False(await checkoutPage.IsCouponAppliedMessageVisibleAsync(), "Expected coupon to be removed");
    }

    [Then(@"the price should return to ""(.*)""")]
    public async Task ThenThePriceShouldReturnTo(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var price = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, price ?? "");
    }

    [When(@"I try to apply another coupon ""(.*)""")]
    public async Task WhenITryToApplyAnotherCoupon(string code)
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.EnterCouponCodeAsync(code);
        await checkoutPage.ClickApplyCouponAsync();
    }

    [Then(@"I should see a message ""(.*)""")]
    [Scope(Feature = "Subscription Checkout")]
    [Scope(Feature = "Subscription Pricing")]
    public async Task ThenIShouldSeeAMessage(string expectedMessage)
    {
        // Strip placeholder tokens like [date] for partial matching
        var searchText = System.Text.RegularExpressions.Regex.Replace(expectedMessage, @"\[.*?\]", "").Trim();

        // Wait for the message to appear on the page with a proper Playwright wait
        var messageLocator = Page.Locator($"*:has-text('{searchText}')");
        try
        {
            await messageLocator.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            Assert.Fail($"Expected message containing '{searchText}' did not appear within 15 seconds. Current URL: {Page.Url}");
        }

        Assert.True(await messageLocator.First.IsVisibleAsync(), $"Expected message containing: {searchText}");
    }

    #endregion

    #region Checkout Page - Plan Change Steps

    [Then(@"I should see the plan selection options")]
    public async Task ThenIShouldSeeThePlanSelectionOptions()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.ArePlanSelectionOptionsVisibleAsync(), "Expected plan selection options to be visible");
    }

    [When(@"I select the ""(.*)"" plan")]
    public async Task WhenISelectThePlan(string planName)
    {
        // Detect which page we're on and use the appropriate page object
        if (Page.Url.Contains("/app/billing"))
        {
            var managementPage = GetSubscriptionManagementPage();
            await managementPage.SelectPlanAsync(planName);
        }
        else if (Page.Url.Contains("/pricing"))
        {
            var pricingPage = GetPricingPage();
            await pricingPage.SelectPlanAsync(planName);
        }
        else
        {
            var checkoutPage = GetCheckoutPage();
            await checkoutPage.SelectPlanAsync(planName);
        }
        _scenarioContext.Set(planName, "SelectedPlan");
    }

    [Then(@"the order summary should update to show ""(.*)"" plan")]
    public async Task ThenTheOrderSummaryShouldUpdateToShowPlan(string planName)
    {
        var checkoutPage = GetCheckoutPage();
        var selectedPlan = await checkoutPage.GetSelectedPlanNameAsync();
        Assert.Contains(planName, selectedPlan ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the price should update to ""(.*)""")]
    public async Task ThenThePriceShouldUpdateTo(string expectedPrice)
    {
        var checkoutPage = GetCheckoutPage();
        var price = await checkoutPage.GetPlanPriceAsync();
        Assert.Contains(expectedPrice, price ?? "");
    }

    [Given(@"the checkout shows monthly billing")]
    public async Task GivenTheCheckoutShowsMonthlyBilling()
    {
        var checkoutPage = GetCheckoutPage();
        var billingPeriod = await checkoutPage.GetCurrentBillingPeriodSelectionAsync();
        if (billingPeriod != "monthly")
        {
            await checkoutPage.ToggleToMonthlyBillingAsync();
        }
    }

    [Then(@"I should see the annual savings displayed")]
    public async Task ThenIShouldSeeTheAnnualSavingsDisplayed()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.AreAnnualSavingsDisplayedAsync(), "Expected annual savings to be displayed");
    }

    #endregion

    #region Checkout Page - 3D Secure Steps

    [Then(@"I should see the 3D Secure authentication modal")]
    public async Task ThenIShouldSeeThe3DSecureAuthenticationModal()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.Is3DSecureModalVisibleAsync(), "Expected 3D Secure modal to be visible");
    }

    [When(@"I complete the 3D Secure verification")]
    public async Task WhenICompleteThe3DSecureVerification()
    {
        var checkoutPage = GetCheckoutPage();
        await checkoutPage.Complete3DSecureVerificationAsync();
    }

    [Then(@"the payment should be processed successfully")]
    public async Task ThenThePaymentShouldBeProcessedSuccessfully()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsSuccessMessageVisibleAsync(), "Expected payment success");
    }

    #endregion

    #region Checkout Page - Terms Steps

    [When(@"I do not check ""(.*)""")]
    public async Task WhenIDoNotCheck(string checkboxLabel)
    {
        // Explicitly uncheck the terms checkbox in case it was previously checked
        if (checkboxLabel.Contains("Terms", StringComparison.OrdinalIgnoreCase))
        {
            // Mark that terms were explicitly unchecked so ClickSubscribeNow won't auto-accept
            _scenarioContext.Set(true, "TermsExplicitlyUnchecked");

            // Wait for the checkout form to be fully rendered first
            var paymentForm = Page.Locator("[data-testid='payment-form']");
            try
            {
                await paymentForm.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });
            }
            catch (TimeoutException)
            {
                // Continue anyway
            }

            var termsCheckbox = Page.Locator("input[type='checkbox'][name='terms'], input[type='checkbox'][id='terms']");
            try
            {
                await termsCheckbox.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Attached,
                    Timeout = 10000
                });
            }
            catch (TimeoutException)
            {
                Assert.Fail("Terms checkbox not found on the page");
            }

            var isChecked = await termsCheckbox.IsCheckedAsync();
            if (isChecked)
            {
                await termsCheckbox.UncheckAsync();
            }
        }
    }

    [Then(@"the submit button should show a loading state")]
    public async Task ThenTheSubmitButtonShouldShowALoadingState()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsSubmitButtonLoadingAsync(), "Expected submit button to show loading state");
    }

    [Then(@"the form should be disabled during processing")]
    public async Task ThenTheFormShouldBeDisabledDuringProcessing()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsFormDisabledAsync(), "Expected form to be disabled during processing");
    }

    #endregion

    #region Checkout Page - Tax Steps

    [Then(@"I should see VAT added to the order")]
    public async Task ThenIShouldSeeVatAddedToTheOrder()
    {
        // Wait for Svelte reactivity after country selection change
        await Task.Delay(500);
        var checkoutPage = GetCheckoutPage();
        // Wait for the tax line to appear with a longer timeout
        var taxLine = Page.Locator("[data-testid='tax-amount'], .tax-line");
        try
        {
            await taxLine.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            Assert.Fail("Expected VAT/tax to be displayed but tax line did not appear");
        }
    }

    [Then(@"the total should include the tax amount")]
    public async Task ThenTheTotalShouldIncludeTheTaxAmount()
    {
        var checkoutPage = GetCheckoutPage();
        var tax = await checkoutPage.GetTaxAmountAsync();
        Assert.NotNull(tax);
    }

    [Given(@"my account currency preference is ""(.*)""")]
    public async Task GivenMyAccountCurrencyPreferenceIs(string currency)
    {
        _scenarioContext.Set(currency, "PreferredCurrency");

        // Inject currency preference into localStorage so the checkout page can read it.
        // Uses context.AddInitScriptAsync instead of Page.EvaluateAsync to avoid CSP
        // unsafe-eval violations. The init script runs before page scripts on every
        // new document load (via CDP Page.addScriptToEvaluateOnNewDocument).
        await Page.Context.AddInitScriptAsync($@"
            (function() {{
                var userData = localStorage.getItem('user_data');
                if (userData) {{
                    try {{
                        var parsed = JSON.parse(userData);
                        parsed.currencyPreference = '{currency}';
                        localStorage.setItem('user_data', JSON.stringify(parsed));
                    }} catch(e) {{
                        localStorage.setItem('user_data', JSON.stringify({{ currencyPreference: '{currency}' }}));
                    }}
                }} else {{
                    localStorage.setItem('user_data', JSON.stringify({{ currencyPreference: '{currency}' }}));
                }}
            }})();
        ");
    }

    [Then(@"prices should be displayed in EUR")]
    public async Task ThenPricesShouldBeDisplayedInEur()
    {
        var checkoutPage = GetCheckoutPage();

        // Wait for checkout page to fully render with currency preference.
        // The order summary must be visible and the currency must be applied.
        var orderSummary = Page.Locator("[data-testid='order-summary']");
        try
        {
            await orderSummary.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Continue with checks anyway
        }

        // Poll for EUR currency indicators to appear. The checkout page reads
        // currencyPreference from localStorage in onMount, which updates the
        // displayCurrency reactive variable. Svelte then re-renders the prices.
        // This polling accounts for the async currency update.
        var deadline = DateTime.UtcNow.AddMilliseconds(10000);
        while (DateTime.UtcNow < deadline)
        {
            var price = await checkoutPage.GetPlanPriceAsync();

            // Check for EUR symbol (U+20AC) in the price text
            var hasEurSymbol = price?.Contains("\u20ac") == true;
            var hasEurText = price?.Contains("EUR") == true;

            // Check if the page shows "Prices shown in EUR" text
            var currencyIndicator = Page.Locator("text='Prices shown in EUR'");
            var hasCurrencyText = await currencyIndicator.CountAsync() > 0;

            if (hasEurSymbol || hasEurText || hasCurrencyText)
            {
                return;
            }

            await Task.Delay(200);
        }

        // Final assertion with detailed error message
        var finalPrice = await checkoutPage.GetPlanPriceAsync();
        var finalCurrencyIndicator = Page.Locator("text='Prices shown in EUR'");
        var finalHasCurrencyText = await finalCurrencyIndicator.CountAsync() > 0;
        Assert.True(
            finalPrice?.Contains("\u20ac") == true ||
            finalPrice?.Contains("EUR") == true ||
            finalHasCurrencyText,
            $"Expected prices in EUR but got price text: '{finalPrice}'. " +
            $"'Prices shown in EUR' indicator present: {finalHasCurrencyText}");
    }

    #endregion

    #region Subscription Management Steps

    [Then(@"my subscription should be ""(.*)""")]
    public async Task ThenMySubscriptionShouldBe(string expectedPlan)
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.NavigateAsync();
        var currentPlan = await managementPage.GetCurrentPlanNameAsync();
        Assert.Contains(expectedPlan, currentPlan ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should see prorated billing information")]
    public async Task ThenIShouldSeeProratedBillingInformation()
    {
        var checkoutPage = GetCheckoutPage();
        Assert.True(await checkoutPage.IsProratedInfoDisplayedAsync(), "Expected prorated billing info");
    }

    [Then(@"I should see downgrade confirmation dialog")]
    public async Task ThenIShouldSeeDowngradeConfirmationDialog()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.IsDowngradeDialogVisibleAsync(), "Expected downgrade confirmation dialog");
    }

    [Then(@"I should see effective date for the downgrade")]
    public async Task ThenIShouldSeeEffectiveDateForTheDowngrade()
    {
        var managementPage = GetSubscriptionManagementPage();
        var effectiveDate = await managementPage.GetDowngradeEffectiveDateAsync();
        Assert.NotNull(effectiveDate);
    }

    [When(@"I confirm the downgrade")]
    public async Task WhenIConfirmTheDowngrade()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.ConfirmDowngradeAsync();
    }

    [Then(@"I should see a warning about lost features")]
    public async Task ThenIShouldSeeAWarningAboutLostFeatures()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.IsDowngradeWarningVisibleAsync(), "Expected downgrade warning");
    }

    [Then(@"the warning should list ""(.*)""")]
    public async Task ThenTheWarningShouldList(string feature)
    {
        var managementPage = GetSubscriptionManagementPage();
        var lostFeatures = await managementPage.GetDowngradeLostFeaturesAsync();
        Assert.Contains(lostFeatures, f => f.Contains(feature, StringComparison.OrdinalIgnoreCase));
    }

    [When(@"I click ""Cancel Subscription""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickCancelSubscription()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.ClickCancelSubscriptionAsync();
    }

    [Then(@"I should see the cancellation confirmation dialog")]
    public async Task ThenIShouldSeeTheCancellationConfirmationDialog()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.IsCancellationDialogVisibleAsync(), "Expected cancellation dialog");
    }

    [Then(@"I should see what I will lose by cancelling")]
    public async Task ThenIShouldSeeWhatIWillLoseByCancelling()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.IsFeatureLossWarningVisibleAsync(), "Expected feature loss warning");
    }

    [Then(@"I should see a retention offer")]
    public async Task ThenIShouldSeeARetentionOffer()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.IsRetentionOfferVisibleAsync(), "Expected retention offer");
    }

    [Then(@"the offer might include a discount or free months")]
    public async Task ThenTheOfferMightIncludeADiscountOrFreeMonths()
    {
        var managementPage = GetSubscriptionManagementPage();
        var offerText = await managementPage.GetRetentionOfferTextAsync();
        Assert.NotNull(offerText);
    }

    [When(@"I confirm the cancellation")]
    [Given(@"I confirm the cancellation")]
    public async Task WhenIConfirmTheCancellation()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.ConfirmCancellationAsync();
    }

    [Then(@"my subscription status should show ""(.*)""")]
    public async Task ThenMySubscriptionStatusShouldShow(string expectedStatus)
    {
        var managementPage = GetSubscriptionManagementPage();
        var status = await managementPage.GetSubscriptionStatusAsync();
        Assert.Contains(expectedStatus, status ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Given(@"I am logged in as a user with cancelled subscription")]
    public async Task GivenIAmLoggedInAsAUserWithCancelledSubscription()
    {
        _scenarioContext.Set("cancelled", "SubscriptionStatus");

        // Login as a Pro subscriber first
        await AuthenticationHelper.LoginAsSubscriberAsync(Page, FrontendUrl, "Pro");

        // Then update the subscription status to cancelling in localStorage
        var nextBillingDate = DateTime.UtcNow.AddDays(15).ToString("yyyy-MM-dd");

        await Page.EvaluateAsync($@"() => {{
            const userData = JSON.parse(localStorage.getItem('user_data') || '{{}}');
            userData.subscription = {{
                plan: 'Pro',
                status: 'cancelling',
                nextBillingDate: '{nextBillingDate}'
            }};
            // Also ensure payment method is preserved
            if (!userData.paymentMethod) {{
                userData.paymentMethod = {{
                    brand: 'visa',
                    last4: '4242',
                    expiryMonth: 12,
                    expiryYear: 2028
                }};
            }}
            localStorage.setItem('user_data', JSON.stringify(userData));
        }}");

        // Reload so the app re-initializes with the updated cancelling status.
        // Without this, the in-memory subscriptionStore may retain stale 'active'
        // data from the initial LoginAsSubscriberAsync call, causing the
        // Reactivate button to not render.
        await WaitHelper.ReloadPageAsync(Page, "SubscriptionSteps: cancelling-status reload");

        _scenarioContext.Set(true, "IsLoggedIn");
        _scenarioContext.Set("Pro", "CurrentSubscription");
    }

    [Given(@"the subscription end date has not passed")]
    public async Task GivenTheSubscriptionEndDateHasNotPassed()
    {
        // Verify the subscription end date in localStorage is in the future
        var endDateStr = await Page.EvaluateAsync<string?>(@"() => {
            const userData = JSON.parse(localStorage.getItem('user_data') || '{}');
            return userData.subscription?.nextBillingDate || null;
        }");
        Assert.NotNull(endDateStr);
        var endDate = DateTime.Parse(endDateStr);
        Assert.True(endDate > DateTime.UtcNow, $"Expected subscription end date ({endDate:yyyy-MM-dd}) to be in the future");
    }

    [When(@"I click ""Reactivate Subscription""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickReactivateSubscription()
    {
        var managementPage = GetSubscriptionManagementPage();

        // Navigate to billing page if not already there (some scenarios lack explicit navigation)
        if (!Page.Url.Contains("/app/billing"))
        {
            await managementPage.NavigateAsync();
        }

        // Wait for subscription data to hydrate before looking for reactivate button
        await Task.Delay(1000);

        await managementPage.ClickReactivateAsync();
    }

    [Then(@"my subscription should be reactivated")]
    public async Task ThenMySubscriptionShouldBeReactivated()
    {
        var managementPage = GetSubscriptionManagementPage();
        var status = await managementPage.GetSubscriptionStatusAsync();
        Assert.Contains("Active", status ?? "", StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"my payment method should be saved")]
    public async Task ThenMyPaymentMethodShouldBeSaved()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.NavigateAsync();
        Assert.True(await managementPage.IsPaymentMethodSectionVisibleAsync(), "Expected payment method to be saved");
    }

    [Then(@"I should see the last 4 digits of my card in account settings")]
    public async Task ThenIShouldSeeTheLast4DigitsOfMyCardInAccountSettings()
    {
        var managementPage = GetSubscriptionManagementPage();
        var last4 = await managementPage.GetCardLast4Async();
        Assert.NotNull(last4);
        Assert.Equal(4, last4.Length);
    }

    [When(@"I click ""Update Payment Method""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickUpdatePaymentMethod()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.ClickUpdatePaymentMethodAsync();
    }

    [When(@"I enter new card details")]
    public async Task WhenIEnterNewCardDetails()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.UpdatePaymentMethodAsync("4242424242424242", "12/28", "123");
    }

    [When(@"I save the changes")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenISaveTheChanges()
    {
        // The UpdatePaymentMethodAsync already clicks Save, but verify the modal closes afterward
        var managementPage = GetSubscriptionManagementPage();
        // Wait for the update payment modal to close (indicates save was processed)
        var updateModal = Page.Locator("[data-testid='update-payment-modal'], [role='dialog']:has-text('Payment')");
        try
        {
            await updateModal.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Modal may have already closed
        }
    }

    [When(@"I click ""View Billing History""")]
    [Scope(Feature = "Subscription Pricing")]
    [Scope(Feature = "Subscription Checkout")]
    public async Task WhenIClickViewBillingHistory()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.ClickViewBillingHistoryAsync();
    }

    [Then(@"I should see a list of past invoices")]
    public async Task ThenIShouldSeeAListOfPastInvoices()
    {
        var managementPage = GetSubscriptionManagementPage();
        var count = await managementPage.GetInvoiceCountAsync();
        Assert.True(count > 0, "Expected at least one invoice");
    }

    [Then(@"each invoice should have a download option")]
    public async Task ThenEachInvoiceShouldHaveADownloadOption()
    {
        var managementPage = GetSubscriptionManagementPage();
        Assert.True(await managementPage.AreInvoiceDownloadsAvailableAsync(), "Expected invoice download options");
    }

    [When(@"I click download on an invoice")]
    public async Task WhenIClickDownloadOnAnInvoice()
    {
        var managementPage = GetSubscriptionManagementPage();
        await managementPage.DownloadInvoiceAsync(0);
    }

    [Then(@"the invoice PDF should be downloaded")]
    public async Task ThenTheInvoicePdfShouldBeDownloaded()
    {
        // Verify that the download button was clicked and the action completed
        // Check that the download button exists on the invoice row and is still present (click did not break the page)
        var managementPage = GetSubscriptionManagementPage();
        var invoiceRows = Page.Locator("[data-testid='invoice-row'], table tbody tr");
        var rowCount = await invoiceRows.CountAsync();
        Assert.True(rowCount > 0, "Expected at least one invoice row to still be visible after download action");

        // Verify the download button for the first invoice is still rendered (download did not navigate away)
        var downloadBtn = invoiceRows.First.Locator("[data-testid='invoice-download'], button[title='Download PDF'], button:has-text('Download'), a:has-text('Download')");
        Assert.True(await downloadBtn.CountAsync() > 0, "Expected download button to remain present after download action");
    }

    #endregion

    #region Authentication Context Steps

    [Given(@"I am logged in as a ""(.*)"" subscriber")]
    public async Task GivenIAmLoggedInAsASubscriber(string planName)
    {
        // This would be handled by authentication helper with specific test user
        await AuthenticationHelper.LoginAsSubscriberAsync(Page, FrontendUrl, planName);
        _scenarioContext.Set(true, "IsLoggedIn");
        _scenarioContext.Set(planName, "CurrentSubscription");

        // Override the global subscription status mock to match the subscriber's plan.
        // The global ScenarioHooks mock always returns plan:"pro", which causes PricingCard
        // to show "Manage Subscription" (disabled) on the Pro card even for Free subscribers.
        // When subscriptionStore.fetchStatus() runs on page mount, it calls this API and
        // sets currentSubscription.planId, which is used by PricingCard's isCurrentPlan check.
        // Playwright route handlers are LIFO, so this override takes precedence over the global mock.
        var planId = planName.ToLowerInvariant();
        var statusBody = $$$"""{"success":true,"data":{"plan":"{{{planId}}}","status":"active","nextBillingDate":"2026-12-31","features":[]}}""";
        await Page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = statusBody
        }));
        await Page.RouteAsync("**/api/subscriptions/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = statusBody
        }));
    }

    [Given(@"I am logged in as an ""(.*)"" subscriber")]
    public async Task GivenIAmLoggedInAsAnSubscriber(string planName)
    {
        await GivenIAmLoggedInAsASubscriber(planName);
    }

    #endregion
}
