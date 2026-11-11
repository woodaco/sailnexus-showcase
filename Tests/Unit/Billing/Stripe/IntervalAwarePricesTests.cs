using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Users;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S05 (FIND-082): annual billing was offered (pricing toggle, checkout summary at
/// monthly × 10) but every checkout was created on the plan's monthly price — the backend
/// took no interval and the price lookup hardcoded <c>"month"</c>. These pins run the real
/// checkout / lifecycle stack against the Stripe simulator.
/// </summary>
public sealed class IntervalAwarePricesTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task AnnualCheckout_CreatesTheSessionOnTheYearlyPrice()
    {
        var s = await ArrangeAsync();

        var result = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl, "year");

        result.SessionId.Should().StartWith("cs_test_sim_");
        var create = s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().ContainSingle().Subject;
        create.Param("line_items[0][price]").Should().Be(StripeSimulator.PriceId("pro", "year"),
            "an annual checkout is billed on the plan's yearly price, not its monthly one");
        create.Param("metadata[interval]").Should().Be("year");
        create.Param("subscription_data[metadata][interval]").Should().Be("year");
        s.Sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("month")]
    [InlineData("monthly")]
    public async Task MonthlyOrOmittedInterval_CreatesTheSessionOnTheMonthlyPrice(string? interval)
    {
        var s = await ArrangeAsync();

        await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "basic", SuccessUrl, CancelUrl, interval);

        var create = s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().ContainSingle().Subject;
        create.Param("line_items[0][price]").Should().Be(StripeSimulator.PriceId("basic", "month"));
        create.Param("metadata[interval]").Should().Be("month");
    }

    [Fact]
    public async Task AnnualCompletion_RecordsTheYearlyIntervalAndAmount()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl, "annual");

        await s.Checkout.HandleCheckoutSessionCompletedAsync(Parse(s.Sim.CompleteCheckout(created.SessionId)));

        var row = (await s.Db.UserSubscriptions.ToListAsync()).Should().ContainSingle().Subject;
        row.PlanId.Should().Be("enterprise");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("enterprise", "year"));
        row.Interval.Should().Be("year");
        row.AmountCents.Should().Be(99000);
        row.Amount.Should().Be(990m, "the recorded amount is the yearly price billed, not the monthly catalog price");
        row.CurrentPeriodEnd.Should().BeAfter(DateTime.UtcNow.AddMonths(11));

        var dto = await s.Lifecycle.GetUserSubscriptionAsync(s.User.Id);
        dto!.Interval.Should().Be("year");
        dto.Amount.Should().Be(990m);
    }

    [Theory]
    [InlineData("weekly")]
    [InlineData("quarter")]
    public async Task UnknownInterval_IsRefusedBeforeAnyStripeCall(string interval)
    {
        var s = await ArrangeAsync();

        var act = () => s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl, interval);

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*interval*");
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().BeEmpty();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/customers").Should().BeEmpty();
    }

    [Fact]
    public async Task AnnualCheckout_ForAPlanNotSoldAnnually_IsRefused()
    {
        // Every purchasable plan is sold annually today, so the "not sold per year" guard is
        // reached through the pure price lookup; checkout of the monthly-only fixture plan is
        // refused earlier, as not purchasable (S06), before any Stripe call.
        var s = await ArrangeAsync();
        SubscriptionPlanCatalog.PredefinedPlans["free"].PriceFor(BillingInterval.Year).Should().BeNull();

        var act = () => s.Checkout.CreateCheckoutSessionAsync(
            s.User.Id, "test-favorites-limit-50", SuccessUrl, CancelUrl, "year");

        await act.Should().ThrowAsync<PlanNotPurchasableException>();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().BeEmpty();
    }

    [Fact]
    public async Task Controller_PassesTheRequestedIntervalThrough_AndAnswers400ForAnUnknownOne()
    {
        var s = await ArrangeAsync();
        var controller = Controller(s);

        var ok = await controller.CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = "pro", SuccessUrl = SuccessUrl, CancelUrl = CancelUrl, Interval = "year",
        });
        ok.Result.Should().BeOfType<OkObjectResult>();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().ContainSingle()
            .Which.Param("line_items[0][price]").Should().Be(StripeSimulator.PriceId("pro", "year"));

        var bad = await controller.CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = "pro", SuccessUrl = SuccessUrl, CancelUrl = CancelUrl, Interval = "fortnight",
        });
        bad.Result.Should().BeOfType<BadRequestObjectResult>();
    }

    [Fact]
    public async Task PriceLookup_MatchesTheCatalogAmount_NotAStalePriceOnTheSameInterval()
    {
        var s = await ArrangeAsync();
        // A yearly price left over from an earlier catalog amount, listed first (newest).
        s.Sim.AddCatalogPrice("pro", "year", 24900);

        var priceId = await s.Context.GetStripePriceIdAsync("pro", "year");

        priceId.Should().Be(StripeSimulator.PriceId("pro", "year"));
    }

    [Fact]
    public async Task PriceLookup_ReturnsNull_ForAnIntervalThePlanIsNotSoldOn()
    {
        var s = await ArrangeAsync();

        (await s.Context.GetStripePriceIdAsync("free", "year")).Should().BeNull();
        s.Sim.Handler.Requests.Should().BeEmpty("no Stripe lookup is needed to know the catalog does not sell it");
    }

    [Fact]
    public async Task ProductInitialisation_CreatesTheMissingYearlyPrice()
    {
        // A Stripe account from before S05: monthly prices only.
        var sim = new StripeSimulator(seedAnnualPrices: false);
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var (context, _) = StripeSimulatorSmokeTests.CreateStack(sim, db);

        await context.EnsureStripeProductExists(SubscriptionPlanCatalog.PredefinedPlans["pro"]);

        var create = sim.Handler.RequestsTo(HttpMethod.Post, "/v1/prices").Should().ContainSingle(
            "only the missing yearly price is created; the monthly one already matches").Subject;
        create.Param("product").Should().Be("prod_sim_pro");
        create.Param("recurring[interval]").Should().Be("year");
        create.Param("unit_amount").Should().Be("29000");
        create.Param("currency").Should().Be("usd");
        create.Param("metadata[plan_id]").Should().Be("pro");
        create.Param("metadata[interval]").Should().Be("year");
        sim.Handler.RequestsTo(HttpMethod.Post, "/v1/products").Should().BeEmpty();

        (await context.GetStripePriceIdAsync("pro", "year")).Should().StartWith("price_sim_created_");
    }

    [Fact]
    public async Task PlanChange_KeepsTheAnnualInterval()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "basic", SuccessUrl, CancelUrl, "year");
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "pro" });

        var update = s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{session.SubscriptionId}")
            .Should().ContainSingle().Subject;
        update.Param("items[0][price]").Should().Be(StripeSimulator.PriceId("pro", "year"),
            "an annual subscriber changing plan stays on annual billing");
        updated.PlanId.Should().Be("pro");
        updated.Interval.Should().Be("year");
        updated.Amount.Should().Be(290m);
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro", "year"));
        row.AmountCents.Should().Be(29000);
    }

    [Fact]
    public async Task AnnualSubscriber_DowngradingToFree_IsScheduledOnFreesMonthlyPrice()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "basic", SuccessUrl, CancelUrl, "year");
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);

        // The billing page's Change Plan dialog sends no interval for a downgrade to Free.
        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "free" });

        // S10 (FIND-103): the downgrade waits for the end of the paid year, on Free's
        // monthly price (Free is sold monthly only, so the kept annual interval falls back).
        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{session.SubscriptionId}").Should().BeEmpty();
        var schedule = s.Sim.Schedules.Values.Should().ContainSingle().Subject;
        schedule.Phases[^1].Items.Single().Price.Should().Be(StripeSimulator.PriceId("free", "month"));
        updated.PlanId.Should().Be("basic");
        updated.Interval.Should().Be("year");
        updated.PendingPlanId.Should().Be("free");
        updated.PendingInterval.Should().Be("month");
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("basic", "year"));
        row.PendingPlanId.Should().Be("free");
        row.PendingInterval.Should().Be("month");
    }

    [Fact]
    public async Task PlanChange_WithAnExplicitIntervalThePlanLacks_IsRefused()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "basic", SuccessUrl, CancelUrl, "year");
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);

        var act = () => s.Lifecycle.UpdateSubscriptionAsync(s.User.Id,
            new UpdateSubscriptionRequest { PlanId = "free", Interval = "year" });

        await act.Should().ThrowAsync<ArgumentException>();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{session.SubscriptionId}").Should().BeEmpty();
        (await s.Db.UserSubscriptions.SingleAsync()).PlanId.Should().Be("basic");
    }

    [Fact]
    public async Task IntervalChange_MovesTheSubscriptionToTheOtherPrice()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { Interval = "year" });

        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{session.SubscriptionId}")
            .Should().ContainSingle().Which.Param("items[0][price]").Should().Be(StripeSimulator.PriceId("pro", "year"));
        updated.PlanId.Should().Be("pro");
        updated.Interval.Should().Be("year");
        updated.Amount.Should().Be(290m);
    }

    [Fact]
    public async Task SubscriptionUpdatedWebhook_OnAYearlyPrice_RecordsTheYearlyAmount()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);

        // Switched to annual in the Customer Portal: Stripe tells us only via the event.
        s.Sim.SetSubscriptionPrice(session.SubscriptionId, s.Sim.CatalogPriceJson("pro", interval: "year"));
        var evt = EventUtility.ParseEvent(s.Sim.SubscriptionEvent("customer.subscription.updated", session.SubscriptionId));
        await s.Checkout.HandleSubscriptionUpdatedAsync((Stripe.Subscription)evt.Data.Object);

        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.Interval.Should().Be("year");
        row.AmountCents.Should().Be(29000);
        row.Amount.Should().Be(290m);
    }

    [Fact]
    public void Catalog_SellsEveryPaidPlanMonthlyAndAnnually_AtTheAdvertisedDiscount()
    {
        var paid = SubscriptionPlanCatalog.PredefinedPlans.Values.Where(p => p.Price > 0).ToList();
        paid.Should().NotBeEmpty();
        foreach (var plan in paid)
        {
            plan.Intervals.Should().Equal("month", "year");
            plan.AnnualPrice.Should().Be(plan.Price * SubscriptionPlanCatalog.AnnualMonthsCharged,
                $"{plan.Id}: the pricing page advertises annual as two months free (Save 17%)");
            SubscriptionPlanCatalog.MapPlanConfigToDto(plan).AnnualPrice.Should().Be(plan.AnnualPrice);
            SubscriptionPlanCatalog.MapPlanConfigToDto(plan).Intervals.Should().Equal("month", "year");
        }

        SubscriptionPlanCatalog.PredefinedPlans["free"].AnnualPrice.Should().BeNull();
        SubscriptionPlanCatalog.PredefinedPlans["free"].Intervals.Should().Equal("month");
    }

    [Theory]
    [InlineData(null, "month")]
    [InlineData("", "month")]
    [InlineData("Month", "month")]
    [InlineData("monthly", "month")]
    [InlineData("year", "year")]
    [InlineData("YEARLY", "year")]
    [InlineData("annual", "year")]
    [InlineData("week", null)]
    public void BillingInterval_Normalize(string? input, string? expected) =>
        BillingInterval.Normalize(input).Should().Be(expected);

    // ------------------------------------------------------------------

    private sealed record Scenario(
        StripeSimulator Sim,
        SailboatNexusContext Db,
        User User,
        SubscriptionStripeContext Context,
        SubscriptionCheckoutService Checkout,
        SubscriptionLifecycleService Lifecycle);

    private static async Task<Scenario> ArrangeAsync()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var lifecycle = new SubscriptionLifecycleService(
            NullLogger<SubscriptionLifecycleService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<ICacheService>().Object,
            new Mock<IMetricsService>().Object,
            context);
        return new Scenario(sim, db, user, context, checkout, lifecycle);
    }

    private static Session Parse(string payload) =>
        (Session)EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret),
            StripeSimulator.WebhookSecret).Data.Object;

    private static SubscriptionController Controller(Scenario s)
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserIdAsync(s.User.AspNetUserId, It.IsAny<CancellationToken>())).ReturnsAsync(s.User.Id);
        var controller = new SubscriptionController(
            null!,
            new Mock<ISubscriptionPlanService>().Object,
            s.Lifecycle,
            s.Checkout,
            new Mock<IBillingAndUsageService>().Object,
            new Mock<IStripeWebhookHandler>().Object,
            users.Object,
            s.Db,
            NullLogger<SubscriptionController>.Instance,
            s.Sim.Settings);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, s.User.AspNetUserId) }, "test")),
            },
        };
        return controller;
    }
}
