using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.Subscription;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Subscription;

/// <summary>
/// Step definitions for billing management feature scenarios.
///
/// The billing page (/app/billing) supports:
///   - Current plan display: plan name, price, billing period
///   - Payment methods: managed on Stripe's hosted portal (S09), no card inputs in the SPA
///   - Cancel subscription: cancellation dialog, retention offer, keep/confirm
///   - Change plan: plan selection dialog, downgrade confirmation
///   - Billing history: list of past invoices and payments
///   - Reactivation: reactivate a cancelled subscription
///   - Authentication guard: redirect to login when not authenticated
///
/// API route mocks are installed via BeforeScenario to ensure predictable responses
/// for subscription and payment endpoints.
/// </summary>
[Binding]
public class BillingManagementSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public BillingManagementSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private bool _billingMocksInstalled;

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    /// <summary>
    /// BeforeScenario hook scoped to the Billing Management feature. Installs API route mocks
    /// for billing-related endpoints that may fail in the E2E test environment.
    /// Order 20 ensures this runs after ScenarioHooks.CreateBrowserContextAsync (Order 10).
    /// </summary>
    [BeforeScenario(Order = 20)]
    [Scope(Feature = "Billing Management")]
    public async Task InstallBillingMocksBeforeScenario()
    {
        await EnsureBillingMocksInstalledAsync();
    }

    /// <summary>
    /// Installs Playwright route mocks for billing-related API endpoints.
    /// The billing page calls the billing portal, billing history, subscription status,
    /// cancellation, reactivation, and plan change endpoints. These may fail in the
    /// InMemory test environment due to missing Stripe/payment provider dependencies.
    /// Mocking ensures predictable behavior.
    /// </summary>
    private const string StripePortalUrl = "https://billing.stripe.test/p/session/bps_e2e";

    private async Task EnsureBillingMocksInstalledAsync()
    {
        if (_billingMocksInstalled) return;
        _billingMocksInstalled = true;

        // POST /api/billing/portal-session (S09) - card management happens on Stripe's
        // hosted Customer Portal; the SPA only asks the API for a portal URL and navigates.
        await Page.RouteAsync("**/api/billing/portal-session", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = "{\"success\":true,\"data\":{\"url\":\"" + StripePortalUrl + "\"}}"
        }));

        // The Stripe portal itself - never leave the test network.
        await Page.RouteAsync("https://billing.stripe.test/**", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "text/html",
            Body = "<!doctype html><title>Stripe billing portal (E2E stand-in)</title><h1>Stripe portal</h1>"
        }));

        // GET /api/subscription/billing-history - past invoices
        await Page.RouteAsync("**/api/subscription/billing-history**", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """
            {
                "Success": true,
                "success": true,
                "Data": [
                    {
                        "id": "inv_001",
                        "date": "2026-02-01T00:00:00Z",
                        "amount": 29.99,
                        "status": "paid",
                        "description": "Pro Plan - Monthly"
                    },
                    {
                        "id": "inv_002",
                        "date": "2026-01-01T00:00:00Z",
                        "amount": 29.99,
                        "status": "paid",
                        "description": "Pro Plan - Monthly"
                    }
                ],
                "data": [
                    {
                        "id": "inv_001",
                        "date": "2026-02-01T00:00:00Z",
                        "amount": 29.99,
                        "status": "paid",
                        "description": "Pro Plan - Monthly"
                    },
                    {
                        "id": "inv_002",
                        "date": "2026-01-01T00:00:00Z",
                        "amount": 29.99,
                        "status": "paid",
                        "description": "Pro Plan - Monthly"
                    }
                ]
            }
            """
        }));

        // POST /api/subscription/cancel - cancel subscription
        await Page.RouteAsync("**/api/subscription/cancel", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Message":"Subscription cancelled successfully","message":"Subscription cancelled successfully"}"""
        }));

        // PUT /api/subscription/update - reactivation clears cancelAtPeriodEnd
        // through the canonical update endpoint (handleReactivate in
        // /app/billing). Stripe is not configured in the E2E stack, so the
        // real call throws; the page reads data.success from this envelope.
        await Page.RouteAsync("**/api/subscription/update", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Data":{"Success":true,"success":true},"data":{"Success":true,"success":true},"Message":"Subscription updated","message":"Subscription updated"}"""
        }));

        // GET /api/subscription/status - subscription status for billing page
        await Page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """
            {
                "Success": true,
                "success": true,
                "Data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "active",
                    "status": "active",
                    "RenewsOn": "2026-03-01T00:00:00Z",
                    "renewsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly"
                },
                "data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "active",
                    "status": "active",
                    "RenewsOn": "2026-03-01T00:00:00Z",
                    "renewsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly"
                }
            }
            """
        }));

        // GET /api/subscription/usage - subscription usage limits
        await Page.RouteAsync("**/api/subscription/usage", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """
            {
                "Success": true,
                "Data": {
                    "planName": "Pro",
                    "favoritesUsed": 5,
                    "maxFavorites": -1,
                    "alertsUsed": 2,
                    "maxAlerts": -1,
                    "savedSearchesUsed": 3,
                    "maxSavedSearches": -1,
                    "canUseAI": true,
                    "canUseSMS": true,
                    "canExportCSV": true,
                    "canExportExcelPdf": true,
                    "canCreateScrapers": true,
                    "canAccessAPI": true,
                    "periodStart": "2026-02-01T00:00:00Z",
                    "periodEnd": "2026-02-28T23:59:59Z",
                    "usagePercentage": 0,
                    "scrapersUsed": 0,
                    "maxScrapers": -1,
                    "apiCallsUsed": 0,
                    "maxApiCalls": -1
                }
            }
            """
        }));

        // POST /api/subscription/change-plan - change subscription plan
        await Page.RouteAsync("**/api/subscription/change-plan", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Message":"Plan changed successfully","message":"Plan changed successfully"}"""
        }));

        // POST /api/subscription/accept-offer - accept retention offer
        await Page.RouteAsync("**/api/subscription/accept-offer", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Message":"Offer accepted","message":"Offer accepted"}"""
        }));
    }

    #region Page Object Helpers

    private BillingPage GetBillingPage()
    {
        if (!_scenarioContext.TryGetValue<BillingPage>("BillingPage", out var billingPage))
        {
            billingPage = new BillingPage(Page, FrontendUrl);
            _scenarioContext.Set(billingPage, "BillingPage");
        }
        return billingPage;
    }

    #endregion

    #region Given Steps

    // NOTE: "I am on the billing page" is defined in NavigationSteps.cs (shared).
    // Do NOT re-define it here to avoid ambiguous step definition errors.

    [Given(@"the subscription status is cancelled")]
    public async Task GivenTheSubscriptionStatusIsCancelled()
    {
        // Override the subscription status mock to return cancelled status.
        // This causes the billing page to show the reactivate button instead of the cancel button.
        // Both 'cancelled' and 'canceled' spellings are included for compatibility.
        await Page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """
            {
                "Success": true,
                "success": true,
                "Data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "cancelled",
                    "status": "cancelled",
                    "CancelledAt": "2026-02-15T00:00:00Z",
                    "cancelledAt": "2026-02-15T00:00:00Z",
                    "EndsOn": "2026-03-01T00:00:00Z",
                    "endsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly",
                    "CancelAtPeriodEnd": true,
                    "cancelAtPeriodEnd": true
                },
                "data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "cancelled",
                    "status": "cancelled",
                    "CancelledAt": "2026-02-15T00:00:00Z",
                    "cancelledAt": "2026-02-15T00:00:00Z",
                    "EndsOn": "2026-03-01T00:00:00Z",
                    "endsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly",
                    "CancelAtPeriodEnd": true,
                    "cancelAtPeriodEnd": true
                }
            }
            """
        }));

        // Also override the alternative status endpoint (plural) for consistency
        await Page.RouteAsync("**/api/subscriptions/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """
            {
                "Success": true,
                "success": true,
                "Data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "cancelled",
                    "status": "cancelled",
                    "CancelAtPeriodEnd": true,
                    "cancelAtPeriodEnd": true,
                    "EndsOn": "2026-03-01T00:00:00Z",
                    "endsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly"
                },
                "data": {
                    "Plan": "pro",
                    "plan": "pro",
                    "Status": "cancelled",
                    "status": "cancelled",
                    "CancelAtPeriodEnd": true,
                    "cancelAtPeriodEnd": true,
                    "EndsOn": "2026-03-01T00:00:00Z",
                    "endsOn": "2026-03-01T00:00:00Z",
                    "Price": 29.99,
                    "price": 29.99,
                    "BillingPeriod": "monthly",
                    "billingPeriod": "monthly"
                }
            }
            """
        }));

        // Register an init script to update localStorage with cancelled subscription
        // status before the page scripts run on reload. Uses AddInitScriptAsync
        // (CDP Page.addScriptToEvaluateOnNewDocument) to bypass CSP restrictions
        // and ensure the data is set before any Svelte hydration.
        await Page.Context.AddInitScriptAsync(@"
            (function() {
                try {
                    var userData = JSON.parse(localStorage.getItem('user_data') || '{}');
                    if (userData.subscription) {
                        userData.subscription.status = 'cancelled';
                        userData.subscription.cancelAtPeriodEnd = true;
                    }
                    localStorage.setItem('user_data', JSON.stringify(userData));
                } catch(e) {}
            })();
        ");

        // Reload the billing page so it picks up the cancelled status.
        // The init script runs before page scripts on the new document load.
        var billingPage = GetBillingPage();
        await billingPage.NavigateAsync();
        await billingPage.WaitForPageLoadedAsync();

        // Wait for the CurrentPlanCard to fully render with the cancelled subscription data.
        // The subscription store hydrates from localStorage (which now has cancelled status),
        // but Svelte's reactivity needs time to propagate the state change to the
        // CurrentPlanCard component which conditionally renders the reactivate button
        // based on subscription.cancelAtPeriodEnd. Additionally, the app layout's
        // initialize() may race with the billing page's onMount, requiring the $effect
        // guard to restore the cancelled state.
        var currentPlanCard = Page.Locator("[data-testid='current-subscription']");
        await currentPlanCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        // Brief delay for Svelte reactivity to propagate cancelAtPeriodEnd to UI
        await Task.Delay(500);
    }

    #endregion

    #region When Steps

    [When(@"I click the cancel subscription button")]
    public async Task WhenIClickTheCancelSubscriptionButton()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickCancelSubscriptionAsync();
    }

    [When(@"I click keep subscription")]
    public async Task WhenIClickKeepSubscription()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickKeepSubscriptionAsync();
    }

    [When(@"I click confirm cancellation")]
    public async Task WhenIClickConfirmCancellation()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickConfirmCancelAsync();
    }

    [When(@"I click manage payment methods")]
    public async Task WhenIClickManagePaymentMethods()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickManageBillingPortalAsync();
    }

    [When(@"I click change plan on billing")]
    public async Task WhenIClickChangePlanOnBilling()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickChangePlanAsync();
    }

    [When(@"I select the free plan on billing")]
    public async Task WhenISelectTheFreePlanOnBilling()
    {
        var billingPage = GetBillingPage();
        await billingPage.SelectPlanAsync("free");
    }

    [When(@"I click the reactivate button")]
    public async Task WhenIClickTheReactivateButton()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickReactivateAsync();
    }

    [When(@"I click accept retention offer")]
    public async Task WhenIClickAcceptRetentionOffer()
    {
        var billingPage = GetBillingPage();
        await billingPage.ClickAcceptOfferAsync();
    }

    [When(@"I navigate to the billing page directly")]
    public async Task WhenINavigateToTheBillingPageDirectly()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/billing", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });
    }

    #endregion

    #region Then Steps

    [Then(@"I should see the billing page")]
    public async Task ThenIShouldSeeTheBillingPage()
    {
        var billingPage = GetBillingPage();
        // The billing page uses data-testid="subscription-management-page"
        var pageContainer = Page.Locator("[data-testid='subscription-management-page']");
        await Assertions.Expect(pageContainer).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see the current plan section")]
    public async Task ThenIShouldSeeTheCurrentPlanSection()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsCurrentPlanVisibleAsync(),
            "Expected the current plan section to be visible on the billing page");
    }

    [Then(@"I should see the Stripe billing portal button")]
    public async Task ThenIShouldSeeTheStripeBillingPortalButton()
    {
        var paymentMethodCard = Page.Locator("[data-testid='payment-method']");
        await Assertions.Expect(paymentMethodCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });
        await Assertions.Expect(Page.Locator("[data-testid='manage-billing-portal']")).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
    }

    [Then(@"I should not see any card input fields")]
    public async Task ThenIShouldNotSeeAnyCardInputFields()
    {
        // S09 / FIND-022: raw card data never touches the SPA.
        var cardFields = Page.Locator(
            "input[autocomplete^='cc-'], input[name*='card' i], input[name*='cvc' i], input[name*='cvv' i], " +
            "input[placeholder*='card' i], input[placeholder*='cvc' i], input[placeholder*='cvv' i], " +
            "[data-testid='update-payment-modal']");
        await Assertions.Expect(cardFields).ToHaveCountAsync(0);
    }

    [Then(@"I should be sent to the Stripe billing portal")]
    public async Task ThenIShouldBeSentToTheStripeBillingPortal()
    {
        await Page.WaitForURLAsync(StripePortalUrl, new PageWaitForURLOptions { Timeout = 10000 });
    }

    [Then(@"I should see the cancellation dialog")]
    public async Task ThenIShouldSeeTheCancellationDialog()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsCancelDialogVisibleAsync(),
            "Expected the cancellation dialog to be visible after clicking cancel");
    }

    [Then(@"I should see the retention offer")]
    public async Task ThenIShouldSeeTheRetentionOffer()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsRetentionOfferVisibleAsync(),
            "Expected the retention offer to be visible in the cancellation dialog");
    }

    [Then(@"the cancellation dialog should be closed")]
    public async Task ThenTheCancellationDialogShouldBeClosed()
    {
        // The cancel dialog uses data-testid="cancellation-dialog" in the frontend
        var cancelDialog = Page.Locator("[data-testid='cancellation-dialog']");
        await Assertions.Expect(cancelDialog).Not.ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see the cancellation success message")]
    public async Task ThenIShouldSeeTheCancellationSuccessMessage()
    {
        // After a confirmed cancellation, subscriptionStore.cancel emits one
        // INFO-type toast ("Subscription Canceled — Your subscription will end
        // on …"); S11 (FIND-100) removed the page's own toast, which also fired
        // on failure. The cancel route mock above answers success, so this is
        // the real success path, not a simulated one. NotificationToast renders these with
        // data-testid="toast-{type}", so the canonical selector here is
        // toast-info — not toast-success. We also keep cancellation-success
        // and a text-based fallback so the step keeps working if the toast
        // type is changed back to success in the future.
        var successIndicator = Page.Locator(
            "[data-testid='cancellation-success'], " +
            "[data-testid='toast-info'], " +
            "[data-testid='toast-success'], " +
            "[data-testid='notification-toast']:has-text('Cancelled'), " +
            "[role='alert']:has-text('Cancelled')");
        await Assertions.Expect(successIndicator.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see the change plan dialog")]
    public async Task ThenIShouldSeeTheChangePlanDialog()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsChangePlanDialogVisibleAsync(),
            "Expected the change plan dialog to be visible");
    }

    [Then(@"I should see the downgrade confirmation")]
    public async Task ThenIShouldSeeTheDowngradeConfirmation()
    {
        var downgradeConfirm = Page.Locator(
            "[data-testid='confirm-downgrade-button'], " +
            "[data-testid='downgrade-confirmation'], " +
            ":text('downgrade')");
        await Assertions.Expect(downgradeConfirm.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see the billing history section")]
    public async Task ThenIShouldSeeTheBillingHistorySection()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsBillingHistoryVisibleAsync(),
            "Expected the billing history section to be visible");
    }

    [Then(@"I should see billing history rows")]
    public async Task ThenIShouldSeeBillingHistoryRows()
    {
        var billingPage = GetBillingPage();
        var count = await billingPage.GetBillingHistoryCountAsync();
        Assert.True(count > 0, $"Expected at least 1 billing history row, but found {count}");
    }

    [Then(@"I should see the reactivate button")]
    public async Task ThenIShouldSeeTheReactivateButton()
    {
        var billingPage = GetBillingPage();
        Assert.True(await billingPage.IsReactivateVisibleAsync(),
            "Expected the reactivate button to be visible for cancelled subscription");
    }

    [Then(@"I should see the reactivation success message")]
    public async Task ThenIShouldSeeTheReactivationSuccessMessage()
    {
        // handleReactivate() in +page.svelte adds a SUCCESS-type notification
        // ("Subscription Reactivated — Subscription reactivated successfully.").
        // NotificationToast renders that as data-testid="toast-success" inside
        // a [data-testid="notification-toast"] container with role="alert".
        // We match all three plus a dedicated reactivation-success hook so the
        // step is resilient to either toast-type or copy changes.
        var successIndicator = Page.Locator(
            "[data-testid='reactivation-success'], " +
            "[data-testid='toast-success'], " +
            "[data-testid='notification-toast']:has-text('Reactivated'), " +
            "[role='alert']:has-text('Reactivated')");
        await Assertions.Expect(successIndicator.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see the plan name displayed")]
    public async Task ThenIShouldSeeThePlanNameDisplayed()
    {
        // CurrentPlanCard.svelte uses data-testid="current-plan-name"
        var planName = Page.Locator("[data-testid='current-plan-name']");
        await Assertions.Expect(planName).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 30000
        });
        var nameText = await planName.TextContentAsync();
        Assert.NotNull(nameText);
        Assert.NotEmpty(nameText);
    }

    [Then(@"I should see the plan price displayed")]
    public async Task ThenIShouldSeeThePlanPriceDisplayed()
    {
        // CurrentPlanCard.svelte uses data-testid="current-plan-price"
        var planPrice = Page.Locator("[data-testid='current-plan-price']");
        await Assertions.Expect(planPrice).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
        var priceText = await planPrice.TextContentAsync();
        Assert.NotNull(priceText);
        Assert.NotEmpty(priceText);
    }

    [Then(@"I should be redirected to the login page")]
    [Scope(Feature = "Billing Management")]
    public async Task ThenIShouldBeRedirectedToTheLoginPage()
    {
        await Assertions.Expect(Page).ToHaveURLAsync(
            new System.Text.RegularExpressions.Regex(@"/login"),
            new PageAssertionsToHaveURLOptions { Timeout = 10000 });
    }

    #endregion
}
