using System.Net;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
/// S10 (FIND-103): a downgrade swapped the price at once, with proration, while the billing
/// page promised the change "at the end of your billing period". Now an upgrade applies now
/// with <c>proration_behavior=always_invoice</c>, and a downgrade puts the subscription on a
/// Stripe Subscription Schedule that switches the price at <c>current_period_end</c>; the row
/// keeps the paid plan (and its entitlements) and records the pending plan and date until the
/// webhook at the period end moves it. These pins run the real lifecycle / checkout services
/// and the webhook processor against the Stripe simulator.
/// </summary>
public sealed class DowngradeAtPeriodEndTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task Upgrade_AppliesNow_AndInvoicesTheProrationImmediately()
    {
        var s = await ArrangeSubscribedAsync("basic");

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "pro" });

        var update = s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}")
            .Should().ContainSingle().Subject;
        update.Param("items[0][price]").Should().Be(StripeSimulator.PriceId("pro"));
        update.Param("proration_behavior").Should().Be("always_invoice",
            "an upgrade is billed now: the prorated difference is invoiced immediately");
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscription_schedules").Should().BeEmpty();
        updated.PlanId.Should().Be("pro");
        updated.PendingPlanId.Should().BeNull();
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.PlanId.Should().Be("pro");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro"));
        row.PendingPlanId.Should().BeNull();
        s.Sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Fact]
    public async Task Downgrade_SchedulesThePriceSwitchAtPeriodEnd_AndKeepsThePaidPlan()
    {
        var s = await ArrangeSubscribedAsync("pro");
        var periodEnd = (await s.Db.UserSubscriptions.SingleAsync()).CurrentPeriodEnd;

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });

        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}")
            .Should().BeEmpty("the price is not swapped now — that was FIND-103");
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscription_schedules")
            .Where(r => r.Path == "/v1/subscription_schedules")
            .Should().ContainSingle().Which.Param("from_subscription").Should().Be(s.SubscriptionId);

        var schedule = s.Sim.Schedules.Values.Should().ContainSingle().Subject;
        s.Sim.ScheduleOf(s.SubscriptionId).Should().Be(schedule.Id);
        schedule.EndBehavior.Should().Be("release", "after the switch the subscription renews on the new price by itself");
        schedule.Phases.Should().HaveCount(2);
        schedule.Phases[0].Items.Single().Price.Should().Be(StripeSimulator.PriceId("pro"),
            "the paid period finishes on the plan paid for");
        schedule.Phases[0].End.Should().Be(new DateTimeOffset(DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc)).ToUnixTimeSeconds());
        schedule.Phases[0].ProrationBehavior.Should().Be("none");
        schedule.Phases[1].Items.Single().Price.Should().Be(StripeSimulator.PriceId("basic"));
        schedule.Phases[1].Iterations.Should().Be(1);
        schedule.Phases[1].ProrationBehavior.Should().Be("none", "a downgrade refunds nothing mid-period");
        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscription_schedules/{schedule.Id}")
            .Should().ContainSingle().Which.Param("proration_behavior").Should().Be("none");

        updated.PlanId.Should().Be("pro");
        updated.PendingPlanId.Should().Be("basic");
        updated.PendingInterval.Should().Be("month");
        updated.PendingChangeAt.Should().Be(periodEnd);

        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.PlanId.Should().Be("pro");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro"));
        row.Amount.Should().Be(29m);
        row.PendingPlanId.Should().Be("basic");
        row.PendingChangeAt.Should().Be(periodEnd);
        row.PendingScheduleId.Should().Be(schedule.Id);
        (await s.Db.SubscriptionHistories.ToListAsync()).Should().Contain(h =>
            h.Action == "downgrade_scheduled" && h.PreviousPlanId == "pro" && h.NewPlanId == "basic");

        SubscriptionPlanCatalog.GetPlanFeatures((await s.Lifecycle.GetUserSubscriptionAsync(s.User.Id))!.PlanId)
            .PlanId.Should().Be("pro", "Pro features stay until the period the user paid for ends");
        s.Sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Fact]
    public async Task ThePlanStaysPro_UntilTheWebhookAtPeriodEnd_ThenMovesAndThePendingChangeClears()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });

        // Mid-period: Stripe reports the subscription (now schedule-managed) unchanged.
        await s.Processor.ProcessAsync(Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId)));
        var row = await Reload(s);
        row.PlanId.Should().Be("pro");
        row.PendingPlanId.Should().Be("basic");

        // The period ends: the schedule's next phase switches the price.
        var renewal = s.Sim.AdvanceToPeriodEnd(s.SubscriptionId);
        (await s.Processor.ProcessAsync(Verify(renewal))).Should().Be(StripeWebhookOutcome.Processed);

        row = await Reload(s);
        row.PlanId.Should().Be("basic");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("basic"));
        row.Amount.Should().Be(9m);
        row.PendingPlanId.Should().BeNull();
        row.PendingChangeAt.Should().BeNull();
        row.PendingScheduleId.Should().BeNull();
        (await s.Lifecycle.GetUserSubscriptionAsync(s.User.Id))!.PlanId.Should().Be("basic");

        // One period later the schedule releases the subscription, which renews on Basic.
        await s.Processor.ProcessAsync(Verify(s.Sim.AdvanceToPeriodEnd(s.SubscriptionId)));
        s.Sim.ScheduleOf(s.SubscriptionId).Should().BeNull();
        (await Reload(s)).PlanId.Should().Be("basic");
    }

    [Fact]
    public async Task AnnualToMonthly_OnTheSamePlan_IsADowngrade_AtTheEndOfThePaidYear()
    {
        var s = await ArrangeSubscribedAsync("pro", "year");

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { Interval = "month" });

        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}").Should().BeEmpty();
        s.Sim.Schedules.Values.Should().ContainSingle().Which.Phases[1].Items.Single().Price
            .Should().Be(StripeSimulator.PriceId("pro", "month"));
        updated.PlanId.Should().Be("pro");
        updated.Interval.Should().Be("year");
        updated.PendingPlanId.Should().Be("pro");
        updated.PendingInterval.Should().Be("month");
    }

    [Fact]
    public async Task MonthlyToAnnual_OnTheSamePlan_IsAnUpgrade_AppliedNow()
    {
        var s = await ArrangeSubscribedAsync("pro");

        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { Interval = "year" });

        var update = s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}")
            .Should().ContainSingle().Subject;
        update.Param("items[0][price]").Should().Be(StripeSimulator.PriceId("pro", "year"));
        update.Param("proration_behavior").Should().Be("always_invoice");
        s.Sim.Schedules.Should().BeEmpty();
    }

    [Fact]
    public async Task Upgrade_WhileADowngradeIsPending_ReleasesTheSchedule_AndAppliesNow()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var schedule = s.Sim.Schedules.Values.Single();

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "enterprise" });

        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscription_schedules/{schedule.Id}/release").Should().ContainSingle();
        schedule.Status.Should().Be("released");
        var update = s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}")
            .Should().ContainSingle().Subject;
        update.Param("items[0][price]").Should().Be(StripeSimulator.PriceId("enterprise"));
        update.Param("proration_behavior").Should().Be("always_invoice");
        updated.PlanId.Should().Be("enterprise");
        updated.PendingPlanId.Should().BeNull();
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.PendingPlanId.Should().BeNull();
        row.PendingScheduleId.Should().BeNull();
        s.Sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Fact]
    public async Task ChoosingTheCurrentPlanAgain_UndoesThePendingDowngrade()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var schedule = s.Sim.Schedules.Values.Single();

        var updated = await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "pro" });

        schedule.Status.Should().Be("released");
        s.Sim.ScheduleOf(s.SubscriptionId).Should().BeNull();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, $"/v1/subscriptions/{s.SubscriptionId}").Should().BeEmpty();
        updated.PlanId.Should().Be("pro");
        updated.PendingPlanId.Should().BeNull();
        (await s.Db.SubscriptionHistories.ToListAsync()).Should().Contain(h => h.Action == "pending_change_canceled");

        // The period end then renews on Pro.
        await s.Processor.ProcessAsync(Verify(s.Sim.AdvanceToPeriodEnd(s.SubscriptionId)));
        (await Reload(s)).PlanId.Should().Be("pro");
    }

    [Fact]
    public async Task ASecondDowngrade_ReplacesTheFirst()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var first = s.Sim.Schedules.Values.Single();

        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "free" });

        first.Status.Should().Be("released");
        var second = s.Sim.Schedules.Values.Single(x => x.Id != first.Id);
        s.Sim.ScheduleOf(s.SubscriptionId).Should().Be(second.Id);
        second.Phases[1].Items.Single().Price.Should().Be(StripeSimulator.PriceId("free"));
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.PlanId.Should().Be("pro");
        row.PendingPlanId.Should().Be("free");
        row.PendingScheduleId.Should().Be(second.Id);

        // The first schedule's release event arrives late: it is not the pending one.
        await s.Processor.ProcessAsync(Verify(StripeWebhookSigner.BuildEvent(
            "subscription_schedule.released", await ScheduleJson(s, first.Id))));
        (await Reload(s)).PendingPlanId.Should().Be("free");
    }

    [Fact]
    public async Task CancelAtPeriodEnd_WhileADowngradeIsPending_ReleasesTheScheduleFirst()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var schedule = s.Sim.Schedules.Values.Single();

        (await s.Lifecycle.CancelSubscriptionAsync(s.User.Id)).Should().BeTrue();

        // Stripe refuses cancel_at_period_end on a schedule-managed subscription (the
        // simulator answers 400), so the release must come first.
        schedule.Status.Should().Be("released");
        System.Text.Json.Nodes.JsonNode.Parse(s.Sim.SubscriptionJson(s.SubscriptionId))!["cancel_at_period_end"]!
            .GetValue<bool>().Should().BeTrue();
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.CancelAtPeriodEnd.Should().BeTrue();
        row.PlanId.Should().Be("pro");
        row.PendingPlanId.Should().BeNull();
    }

    [Fact]
    public async Task ScheduleReleasedInTheStripeDashboard_ClearsThePendingChange()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var schedule = s.Sim.Schedules.Values.Single();

        var released = s.Sim.EndSchedule(schedule.Id, "canceled");
        (await s.Processor.ProcessAsync(Verify(released))).Should().Be(StripeWebhookOutcome.Processed);

        var row = await Reload(s);
        row.PlanId.Should().Be("pro");
        row.PendingPlanId.Should().BeNull();
        row.PendingScheduleId.Should().BeNull();
        (await s.Db.SubscriptionHistories.AsNoTracking().ToListAsync())
            .Should().Contain(h => h.EventType == "subscription_schedule_ended");
    }

    [Fact]
    public async Task Downgrade_OfASubscriptionEndingAtPeriodEnd_IsRefused_BeforeAnyScheduleIsMade()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.CancelSubscriptionAsync(s.User.Id);

        var act = () => s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });

        await act.Should().ThrowAsync<ArgumentException>().WithMessage("*Reactivate*");
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscription_schedules").Should().BeEmpty();
        (await s.Db.UserSubscriptions.SingleAsync()).PendingPlanId.Should().BeNull();
    }

    [Fact]
    public async Task APhaseUpdateStripeRefuses_ReleasesTheNewSchedule_AndRecordsNothing()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.Handler.Override(HttpMethod.Post, "/v1/subscription_schedules/{id}", r =>
            r.Path.EndsWith("/release", StringComparison.Ordinal)
                ? null
                : new FakeStripeResponse(HttpStatusCode.BadRequest,
                    StripeFixtures.Error("parameter_invalid", "Invalid phases")));

        var act = () => s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });

        await act.Should().ThrowAsync<StripeException>();
        s.Sim.Schedules.Values.Should().ContainSingle().Which.Status.Should().Be("released",
            "a half-made schedule is released: the subscription is left as it was");
        s.Sim.ScheduleOf(s.SubscriptionId).Should().BeNull();
        var row = await s.Db.UserSubscriptions.SingleAsync();
        row.PlanId.Should().Be("pro");
        row.PendingPlanId.Should().BeNull();
    }

    [Fact]
    public async Task StatusEndpoint_NamesThePendingPlanAndTheRealDate()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Lifecycle.UpdateSubscriptionAsync(s.User.Id, new UpdateSubscriptionRequest { PlanId = "basic" });
        var periodEnd = (await s.Db.UserSubscriptions.SingleAsync()).CurrentPeriodEnd;

        var result = await Controller(s).GetSubscriptionStatus();

        var body = (ApiResponse<UserSubscriptionDto>)((OkObjectResult)result.Result!).Value!;
        body.Data!.Plan.Should().Be("pro");
        body.Data.PendingPlan.Should().Be("basic");
        body.Data.PendingInterval.Should().Be("month");
        DateTime.Parse(body.Data.PendingChangeAt!, null, System.Globalization.DateTimeStyles.RoundtripKind)
            .Should().Be(DateTime.SpecifyKind(periodEnd, DateTimeKind.Utc));
        body.Data.PendingChangeAt.Should().EndWith("Z", "the SPA formats an unambiguous UTC instant");
    }

    [Theory]
    [InlineData("pro", "month", "basic", "month", true)]
    [InlineData("pro", "month", "free", "month", true)]
    [InlineData("enterprise", "year", "pro", "year", true)]
    [InlineData("pro", "year", "pro", "month", true)]
    [InlineData("pro", "year", "basic", "year", true)]
    [InlineData("pro", "month", "basic", "year", true)]
    [InlineData("basic", "month", "pro", "month", false)]
    [InlineData("basic", "year", "pro", "month", false)]
    [InlineData("pro", "month", "pro", "year", false)]
    [InlineData("free", "month", "basic", "month", false)]
    [InlineData("unknown-plan", "month", "basic", "month", false)]
    public void IsDowngrade_ByTierThenInterval(string from, string fromInterval, string to, string toInterval, bool expected) =>
        SubscriptionPlanCatalog.IsDowngrade(from, fromInterval, to, toInterval).Should().Be(expected);

    // ------------------------------------------------------------------

    private sealed class Scenario
    {
        public required StripeSimulator Sim { get; init; }
        public required SailboatNexusContext Db { get; init; }
        public required User User { get; init; }
        public required SubscriptionCheckoutService Checkout { get; init; }
        public required SubscriptionLifecycleService Lifecycle { get; init; }
        public required StripeWebhookProcessor Processor { get; init; }
        public string SubscriptionId { get; set; } = string.Empty;
    }

    private static async Task<Scenario> ArrangeSubscribedAsync(string planId, string? interval = null)
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var cache = new Mock<ICacheService>().Object;
        var metrics = new Mock<IMetricsService>().Object;
        var s = new Scenario
        {
            Sim = sim,
            Db = db,
            User = user,
            Checkout = checkout,
            Lifecycle = new SubscriptionLifecycleService(
                NullLogger<SubscriptionLifecycleService>.Instance,
                new Mock<IStructuredLoggingService>().Object,
                db,
                cache,
                metrics,
                context),
            Processor = new StripeWebhookProcessor(db, checkout, cache, metrics, NullLogger<StripeWebhookProcessor>.Instance),
        };

        var created = await checkout.CreateCheckoutSessionAsync(user.Id, planId, SuccessUrl, CancelUrl, interval);
        var completed = Verify(sim.CompleteCheckout(created.SessionId));
        (await s.Processor.ProcessAsync(completed)).Should().Be(StripeWebhookOutcome.Processed);
        s.SubscriptionId = ((Session)completed.Data.Object).SubscriptionId;
        return s;
    }

    private static async Task<Models.Subscription.UserSubscription> Reload(Scenario s)
    {
        var row = await s.Db.UserSubscriptions.SingleAsync();
        await s.Db.Entry(row).ReloadAsync();
        return row;
    }

    private static async Task<string> ScheduleJson(Scenario s, string scheduleId)
    {
        var schedule = await new SubscriptionScheduleService(s.Sim.Client).GetAsync(scheduleId);
        return schedule.RawJObject?.ToString() ?? throw new InvalidOperationException("schedule without raw JSON");
    }

    private static Event Verify(string payload) =>
        EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret),
            StripeSimulator.WebhookSecret);

    private static SubscriptionController Controller(Scenario s)
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserIdAsync(s.User.AspNetUserId, It.IsAny<CancellationToken>())).ReturnsAsync(s.User.Id);
        var plans = new Mock<ISubscriptionPlanService>();
        plans.Setup(p => p.GetPlanFeatures(It.IsAny<string>())).Returns(new List<string>());
        var controller = new SubscriptionController(
            null!,
            plans.Object,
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
