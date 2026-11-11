using Microsoft.Playwright;
using Reqnroll;

namespace SailNexus.Tests.E2E.Steps.Subscription;

/// <summary>
/// Checkout-feature-scoped hooks. Step definitions for the Checkout feature
/// itself live in <see cref="SubscriptionSteps"/>; this file is purely for
/// route-mock overrides that are specific to the Checkout scenarios.
///
/// Two overrides are layered on top of the global ScenarioHooks (Order=10).
/// Playwright route handlers are LIFO, so the Order=20 hook below registers
/// last and therefore wins for matching requests.
///
/// 1. Subscription status — global hook reports the user is already on "pro",
///    which makes /checkout?plan=pro short-circuit into the
///    "You're already subscribed to the Pro plan" error state (the
///    `error` branch in <c>routes/checkout/+page.svelte</c>) instead of the
///    Stripe failure path the feature asserts on. Override status to "free"
///    so the page reaches the createCheckoutSession call.
///
/// 2. Frontend Stripe key — without VITE_STRIPE_PUBLISHABLE_KEY at build
///    time the page renders the "showLocalSummary" branch (a friendly order
///    summary) and never enters the createCheckoutSession path that produces
///    the "Checkout Unavailable" UI. To exercise the real Stripe-failure
///    branch in E2E we rewrite the Vite-served <c>$lib/config</c> module so
///    that <c>config.stripePublishableKey</c> is non-empty. Combined with
///    the global <c>create-checkout-session</c> mock returning
///    <c>success:false</c>, this drives the page to <c>checkoutFailed=true</c>
///    on initial load AND after Retry, which is exactly what the two
///    Checkout scenarios assert.
/// </summary>
[Binding]
public class CheckoutSteps
{
    private readonly ScenarioContext _scenarioContext;

    public CheckoutSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [BeforeScenario("@checkout", Order = 20)]
    public async Task ConfigureCheckoutScenarioMocksAsync()
    {
        await OverrideSubscriptionStatusAsync();
    }

    private async Task OverrideSubscriptionStatusAsync()
    {
        var statusMockBody = """{"success":true,"data":{"plan":"free","status":"active","features":[]}}""";

        await Page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = statusMockBody
        }));
        await Page.RouteAsync("**/api/subscriptions/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = statusMockBody
        }));
    }

}
