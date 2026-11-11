using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Controllers.Users;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using SailNexus.Tests.Unit.Enrichment;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S08 (FIND-101 / NEW-F6-07): past-due is visible and recoverable.
/// <list type="bullet">
///   <item>A failed renewal keeps the paid plan for a grace window (config
///   <c>Subscription:PastDueGraceDays</c>, default 7) from the FIRST failure; Stripe's
///   retries inside the window do not extend it. Before S08 a <c>past_due</c> row fell out
///   of <c>ActiveSubscriptions()</c> at once and the payer read as Free.</item>
///   <item>Enforcement at grace−1s keeps Pro; at grace+1s it drops to Free.</item>
///   <item><c>/api/subscription/status</c> exposes <c>pastDue</c>, the plan at stake and
///   <c>graceEndsAt</c> — inside and past the window — so the SPA can say so.</item>
///   <item>A paid invoice (the card was fixed) restores the plan and closes the window.</item>
/// </list>
/// Real handlers against the Stripe simulator, over SQLite so the entitlement predicate is
/// translated to SQL exactly as it is in production.
/// </summary>
public sealed class PastDueGraceTests : IDisposable
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";
    private static readonly TimeSpan ConfiguredGrace = TimeSpan.FromDays(3);

    private readonly List<SailboatNexusContext> _dbs = new();

    public void Dispose()
    {
        foreach (var db in _dbs)
        {
            db.Database.GetDbConnection().Dispose();
            db.Dispose();
        }
    }

    // ------------------------------------------------------------------
    // The bar: enforcement at grace−1s keeps Pro, at grace+1s drops to Free
    // ------------------------------------------------------------------

    [Fact]
    public async Task Enforcement_PastDueRow_KeepsPro_OneSecondBeforeGraceEnds_AndIsFree_OneSecondAfter()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var graceEndsAt = new DateTime(2026, 10, 6, 12, 0, 0, DateTimeKind.Utc);
        db.UserSubscriptions.Add(Row(user, SubscriptionStatus.PastDue, graceEndsAt,
            // The period Stripe could not collect for has already ended: only the grace keeps the plan.
            currentPeriodEnd: graceEndsAt.AddDays(-7)));
        await db.SaveChangesAsync();

        var before = await Enforcement(db, graceEndsAt.AddSeconds(-1)).GetLimitsAsync(user.Id);
        var after = await Enforcement(db, graceEndsAt.AddSeconds(1)).GetLimitsAsync(user.Id);

        before.PlanId.Should().Be("pro", "a failed renewal keeps the plan until the grace window ends");
        before.CanUseAI.Should().BeTrue();
        after.PlanId.Should().Be("free", "once the grace window ends the unpaid plan's features stop");
        after.CanUseAI.Should().BeFalse();
    }

    [Theory]
    [InlineData(SubscriptionStatus.PastDue, -1, true)]
    [InlineData(SubscriptionStatus.PastDue, 1, false)]
    [InlineData(SubscriptionStatus.Unpaid, -1, false)]
    [InlineData(SubscriptionStatus.Canceled, -1, false)]
    public async Task ActiveSubscriptions_TranslatedPredicate_AndInMemoryRule_AgreeOnTheGraceBoundary(
        string status, int secondsFromGraceEnd, bool entitled)
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var graceEndsAt = new DateTime(2026, 10, 6, 12, 0, 0, DateTimeKind.Utc);
        var row = Row(user, status, graceEndsAt, currentPeriodEnd: graceEndsAt.AddDays(-7));
        db.UserSubscriptions.Add(row);
        await db.SaveChangesAsync();
        var at = graceEndsAt.AddSeconds(secondsFromGraceEnd);

        (await db.UserSubscriptions.AsNoTracking().ActiveSubscriptions(at).AnyAsync()).Should().Be(entitled);
        UserSubscriptionQueries.IsEntitled(row.Status, row.CurrentPeriodEnd, row.PastDueGraceEndsAt, at)
            .Should().Be(entitled, "the in-memory rule and the SQL rule cannot drift");
    }

    [Fact]
    public async Task ActiveSubscriptions_PastDueRowWithoutAGraceStamp_DoesNotEntitle()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        db.UserSubscriptions.Add(Row(user, SubscriptionStatus.PastDue, graceEndsAt: null,
            currentPeriodEnd: DateTime.UtcNow.AddDays(20)));
        await db.SaveChangesAsync();

        (await db.UserSubscriptions.AsNoTracking().ActiveSubscriptions().AnyAsync()).Should().BeFalse();
    }

    // ------------------------------------------------------------------
    // Status transitions own the grace window
    // ------------------------------------------------------------------

    [Fact]
    public void ApplyStatus_OpensTheWindowOnce_KeepsItWhenUnpaid_AndClearsItOnRecoveryOrEnd()
    {
        var t0 = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        var row = Row(new User { Id = 1, AspNetUserId = "a", Email = "a@test.local" }, SubscriptionStatus.Active, null, t0);

        row.ApplyStatus(SubscriptionStatus.PastDue, t0, ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().Be(t0 + ConfiguredGrace);

        row.ApplyStatus(SubscriptionStatus.PastDue, t0.AddDays(2), ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().Be(t0 + ConfiguredGrace, "a retry failing later does not extend the grace");

        row.ApplyStatus(SubscriptionStatus.Unpaid, t0.AddDays(5), ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().Be(t0 + ConfiguredGrace, "unpaid keeps the lapsed deadline for the banner");

        row.ApplyStatus(SubscriptionStatus.Active, t0.AddDays(6), ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().BeNull("a recovered subscription has no grace window");

        row.ApplyStatus(SubscriptionStatus.PastDue, t0.AddDays(40), ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().Be(t0.AddDays(40) + ConfiguredGrace, "a new failure after recovery opens a new window");

        row.ApplyStatus(SubscriptionStatus.Canceled, t0.AddDays(41), ConfiguredGrace);
        row.PastDueGraceEndsAt.Should().BeNull();
    }

    [Theory]
    [InlineData(-3, 0)]
    [InlineData(0, 0)]
    [InlineData(10, 10)]
    public void GraceOptions_NegativeDaysMeanNoGrace(int configuredDays, int expectedDays) =>
        new SubscriptionGraceOptions { PastDueGraceDays = configuredDays }.PastDueGrace
            .Should().Be(TimeSpan.FromDays(expectedDays));

    [Fact]
    public void GraceOptions_DefaultIsSevenDays_AndBindsFromTheSubscriptionSection()
    {
        SubscriptionGraceOptions.Resolve(null).Should().Be(TimeSpan.FromDays(7));

        var bound = new SubscriptionGraceOptions();
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Subscription:PastDueGraceDays"] = "10" })
            .Build()
            .GetSection(SubscriptionGraceOptions.SectionName)
            .Bind(bound);
        bound.PastDueGrace.Should().Be(TimeSpan.FromDays(10));
    }

    // ------------------------------------------------------------------
    // Webhooks: fail -> grace -> recover
    // ------------------------------------------------------------------

    [Fact]
    public async Task PaymentFailed_OpensTheConfiguredGraceFromTheFirstFailure_AndTheUserKeepsPro()
    {
        var s = await ArrangeSubscribedAsync("pro");

        var beforeFirst = DateTime.UtcNow;
        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_1", attempt: 1));
        var afterFirst = DateTime.UtcNow;
        var row = await ReloadAsync(s);

        row.Status.Should().Be(SubscriptionStatus.PastDue);
        row.PastDueGraceEndsAt.Should().NotBeNull();
        row.PastDueGraceEndsAt!.Value.Should().BeOnOrAfter(beforeFirst + ConfiguredGrace)
            .And.BeOnOrBefore(afterFirst + ConfiguredGrace, "the window is the configured grace from the failure");
        var firstDeadline = row.PastDueGraceEndsAt;

        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_1", attempt: 2));
        (await ReloadAsync(s)).PastDueGraceEndsAt.Should().Be(firstDeadline, "Stripe's retry does not move the deadline");

        (await Enforcement(s.Db, DateTime.UtcNow).GetLimitsAsync(s.User.Id)).PlanId.Should().Be("pro");
        (await s.Lifecycle.GetUserSubscriptionAsync(s.User.Id))!.PlanId.Should().Be("pro");
        var history = await s.Db.SubscriptionHistories.AsNoTracking()
            .Where(h => h.EventType == "payment_failed").ToListAsync();
        history.Should().HaveCount(2);
        history.Should().OnlyContain(h => h.Description!.Contains("plan kept until"));
    }

    [Fact]
    public async Task PaymentSucceeded_AfterTheCardIsFixed_RestoresTheSubscription_AndClosesTheWindow()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_2", attempt: 1));

        await s.Checkout.HandlePaymentSucceededAsync(Invoice(s, "in_s08_2", attempt: 2, status: "paid"));

        var row = await ReloadAsync(s);
        row.Status.Should().Be(SubscriptionStatus.Active);
        row.PastDueGraceEndsAt.Should().BeNull();
        (await s.Lifecycle.GetPastDueStateAsync(s.User.Id)).Should().BeNull("nothing is owed any more");
    }

    [Fact]
    public async Task PaymentSucceeded_RecoversAnUnpaidSubscriptionPastItsGrace()
    {
        var s = await ArrangeSubscribedAsync("pro");
        var row = await s.Db.UserSubscriptions.SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
        row.ApplyStatus(SubscriptionStatus.PastDue, DateTime.UtcNow.AddDays(-30), ConfiguredGrace);
        row.ApplyStatus(SubscriptionStatus.Unpaid, DateTime.UtcNow.AddDays(-20), ConfiguredGrace);
        await s.Db.SaveChangesAsync();
        (await Enforcement(s.Db, DateTime.UtcNow).GetLimitsAsync(s.User.Id)).PlanId.Should().Be("free");

        await s.Checkout.HandlePaymentSucceededAsync(Invoice(s, "in_s08_3", attempt: 5, status: "paid"));

        (await ReloadAsync(s)).Status.Should().Be(SubscriptionStatus.Active);
        (await Enforcement(s.Db, DateTime.UtcNow).GetLimitsAsync(s.User.Id)).PlanId.Should().Be("pro",
            "fixing the card is the way back to the plan");
    }

    [Fact]
    public async Task SubscriptionUpdated_ToPastDue_OpensTheWindow_AndBackToActiveClosesIt()
    {
        var s = await ArrangeSubscribedAsync("pro");

        s.Sim.SetSubscriptionStatus(s.SubscriptionId, SubscriptionStatus.PastDue);
        await s.Checkout.HandleSubscriptionUpdatedAsync(SubscriptionObject(s));
        var pastDue = await ReloadAsync(s);
        pastDue.Status.Should().Be(SubscriptionStatus.PastDue);
        pastDue.PastDueGraceEndsAt.Should().BeCloseTo(DateTime.UtcNow + ConfiguredGrace, TimeSpan.FromMinutes(1));

        // invoice.payment_failed usually arrives around the same time: it must not move the deadline.
        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_4", attempt: 1));
        (await ReloadAsync(s)).PastDueGraceEndsAt.Should().Be(pastDue.PastDueGraceEndsAt);

        s.Sim.SetSubscriptionStatus(s.SubscriptionId, SubscriptionStatus.Active);
        await s.Checkout.HandleSubscriptionUpdatedAsync(SubscriptionObject(s));
        (await ReloadAsync(s)).PastDueGraceEndsAt.Should().BeNull();
    }

    [Fact]
    public async Task SubscriptionDeleted_WhilePastDue_EndsTheSubscription_AndNothingIsOwed()
    {
        var s = await ArrangeSubscribedAsync("pro");
        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_5", attempt: 1));

        await s.Checkout.HandleSubscriptionDeletedAsync(SubscriptionObject(s));

        var row = await ReloadAsync(s);
        row.Status.Should().Be(SubscriptionStatus.Canceled);
        row.PastDueGraceEndsAt.Should().BeNull();
        (await s.Lifecycle.GetPastDueStateAsync(s.User.Id)).Should().BeNull();
    }

    // ------------------------------------------------------------------
    // /api/subscription/status makes it visible
    // ------------------------------------------------------------------

    [Fact]
    public async Task Status_InsideGrace_ReportsThePaidPlan_PastDue_AndTheDeadline()
    {
        var s = await ArrangeSubscribedAsync("pro");
        // Stripe agrees the subscription is past_due (the status read re-syncs with Stripe).
        s.Sim.SetSubscriptionStatus(s.SubscriptionId, SubscriptionStatus.PastDue);
        await s.Checkout.HandlePaymentFailedAsync(Invoice(s, "in_s08_6", attempt: 1));
        var deadline = (await ReloadAsync(s)).PastDueGraceEndsAt!.Value;

        var dto = await StatusAsync(s);

        dto.Plan.Should().Be("pro", "the grace window keeps the plan (FIND-101: it read Free)");
        dto.Status.Should().Be(SubscriptionStatus.PastDue);
        dto.IsActive.Should().BeTrue();
        dto.PastDue.Should().BeTrue();
        dto.PastDueStatus.Should().Be(SubscriptionStatus.PastDue);
        dto.PastDuePlan.Should().Be("pro");
        dto.GraceEndsAt.Should().EndWith("Z", "the SPA parses it as an instant, never as local time");
        DateTime.Parse(dto.GraceEndsAt!, null, System.Globalization.DateTimeStyles.AdjustToUniversal)
            .Should().BeCloseTo(deadline, TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Status_PastGrace_ReadsFree_ButSaysWhichPlanIsOwed_SoItIsRecoverable()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionStatus(s.SubscriptionId, SubscriptionStatus.PastDue);
        var row = await s.Db.UserSubscriptions.SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
        row.ApplyStatus(SubscriptionStatus.PastDue, DateTime.UtcNow.AddDays(-10), ConfiguredGrace);
        await s.Db.SaveChangesAsync();

        var dto = await StatusAsync(s);

        dto.Plan.Should().Be("free");
        dto.PastDue.Should().BeTrue("the lapsed payment is still visible past the grace window");
        dto.PastDuePlan.Should().Be("pro");
        dto.GraceEndsAt.Should().NotBeNull();
    }

    [Fact]
    public async Task Status_HealthySubscription_IsNotPastDue()
    {
        var s = await ArrangeSubscribedAsync("pro");

        var dto = await StatusAsync(s);

        dto.Plan.Should().Be("pro");
        dto.PastDue.Should().BeFalse();
        dto.PastDuePlan.Should().BeNull();
        dto.GraceEndsAt.Should().BeNull();
    }

    // ------------------------------------------------------------------

    private sealed record Scenario(
        StripeSimulator Sim,
        SailboatNexusContext Db,
        User User,
        SubscriptionCheckoutService Checkout,
        SubscriptionLifecycleService Lifecycle)
    {
        public string SubscriptionId { get; set; } = string.Empty;
    }

    private async Task<Scenario> ArrangeSubscribedAsync(string planId)
    {
        var sim = new StripeSimulator();
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var cache = new Mock<ICacheService>().Object;
        var grace = Options.Create(new SubscriptionGraceOptions { PastDueGraceDays = (int)ConfiguredGrace.TotalDays });
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            new ConfigurationBuilder().Build(),
            sim.Settings,
            sim.Client,
            db,
            cache);
        var checkout = new SubscriptionCheckoutService(
            NullLogger<SubscriptionCheckoutService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            cache,
            new Mock<IMetricsService>().Object,
            context,
            new Mock<ITransactionalEmailService>().Object,
            grace);
        var lifecycle = new SubscriptionLifecycleService(
            NullLogger<SubscriptionLifecycleService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            cache,
            new Mock<IMetricsService>().Object,
            context,
            grace);

        var created = await checkout.CreateCheckoutSessionAsync(user.Id, planId, SuccessUrl, CancelUrl);
        var payload = sim.CompleteCheckout(created.SessionId);
        var session = (Session)EventUtility.ConstructEvent(payload,
            StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret), StripeSimulator.WebhookSecret).Data.Object;
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        return new Scenario(sim, db, user, checkout, lifecycle) { SubscriptionId = session.SubscriptionId };
    }

    private static async Task<UserSubscription> ReloadAsync(Scenario s)
    {
        s.Db.ChangeTracker.Clear();
        return await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
    }

    private static Stripe.Subscription SubscriptionObject(Scenario s) =>
        (Stripe.Subscription)EventUtility.ParseEvent(
            s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId)).Data.Object;

    private static Invoice Invoice(Scenario s, string id, int attempt, string status = "open") =>
        (Invoice)EventUtility.ParseEvent(StripeWebhookSigner.BuildEvent(
            status == "paid" ? "invoice.payment_succeeded" : "invoice.payment_failed",
            StripeFixtures.Render("invoice",
                ("id", id),
                ("amount_due", 2900L),
                ("amount_paid", status == "paid" ? 2900L : 0L),
                ("attempt_count", attempt),
                ("created", DateTimeOffset.UtcNow),
                ("customer", "cus_s08"),
                ("customer_email", s.User.Email),
                ("number", $"S08-{attempt:D4}"),
                ("status", status),
                ("paid_at", status == "paid" ? StripeFixtures.Unix(DateTimeOffset.UtcNow) : (object?)null),
                ("subscription", s.SubscriptionId)))).Data.Object;

    private static async Task<UserSubscriptionDto> StatusAsync(Scenario s)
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
            s.Sim.Settings)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim(ClaimTypes.NameIdentifier, s.User.AspNetUserId) }, "test")),
                },
            },
        };

        var result = await controller.GetSubscriptionStatus();
        var ok = result.Result.Should().BeOfType<OkObjectResult>().Subject;
        return ok.Value.Should().BeOfType<ApiResponse<UserSubscriptionDto>>().Subject.Data!;
    }

    private static SubscriptionEnforcementService Enforcement(SailboatNexusContext db, DateTime nowUtc) =>
        new(db, MockHelpers.CreateMockUserManager().Object,
            NullLogger<SubscriptionEnforcementService>.Instance,
            new Mock<ICacheService>().Object,
            new FixedClock(nowUtc));

    private static UserSubscription Row(User user, string status, DateTime? graceEndsAt, DateTime currentPeriodEnd) => new()
    {
        UserId = user.Id,
        AspNetUserId = user.AspNetUserId,
        StripeSubscriptionId = $"sub_s08_{Guid.NewGuid():N}",
        StripeCustomerId = "cus_s08",
        StripePriceId = StripeSimulator.PriceId("pro"),
        PlanId = "pro",
        Status = status,
        CurrentPeriodStart = currentPeriodEnd.AddMonths(-1),
        CurrentPeriodEnd = currentPeriodEnd,
        PastDueGraceEndsAt = graceEndsAt,
        Source = SubscriptionSource.Stripe,
    };

    private SailboatNexusContext Track(SailboatNexusContext db)
    {
        _dbs.Add(db);
        return db;
    }

    private sealed class FixedClock(DateTime nowUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc));
    }
}
