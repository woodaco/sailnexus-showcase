using System.Security.Claims;
using System.Text.Json;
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
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;
using StripeSubscription = Stripe.Subscription;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S03 (FIND-083): one live subscription per user. A user already billed through Stripe
/// cannot open a second Checkout (409 <c>SUBSCRIPTION_EXISTS</c>, no Stripe call), and when
/// two sessions opened before either completed both complete anyway, the recorded (older)
/// subscription is kept and the newer one is cancelled at Stripe with proration, with
/// history and an in-app notice. Runs the real checkout service against the simulator.
/// </summary>
public sealed class OneLiveSubscriptionPerUserTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    // ------------------------------------------------------------------
    // The checkout guard
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(SubscriptionStatus.Active)]
    [InlineData(SubscriptionStatus.Trialing)]
    [InlineData(SubscriptionStatus.PastDue)]
    [InlineData(SubscriptionStatus.Unpaid)]
    public async Task CreateCheckout_WithALiveStripeSubscription_IsRefused_BeforeASessionOrCustomerIsCreated(string status)
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        await s.Checkout.HandleCheckoutSessionCompletedAsync(Parse(s.Sim.CompleteCheckout(first.SessionId, status: status)));
        var before = s.Sim.Handler.Requests.Count;

        var act = () => s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);

        var refused = (await act.Should().ThrowAsync<SubscriptionExistsException>()).Which;
        refused.CurrentPlanId.Should().Be("pro");
        refused.CurrentStatus.Should().Be(status);
        refused.RequestedPlanId.Should().Be("enterprise");
        var calls = s.Sim.Handler.Requests.Skip(before).ToList();
        calls.Should().OnlyContain(r => r.Method == HttpMethod.Get && r.Path.StartsWith("/v1/subscriptions/", StringComparison.Ordinal),
            "the only Stripe call confirms the live subscription; no customer and no second session is created");
        s.Sim.Sessions.Should().HaveCount(1);
    }

    [Fact]
    public async Task CreateCheckout_WhenStripeSaysTheLiveRowHasEnded_ClosesTheStaleRow_AndProceeds()
    {
        // A missed customer.subscription.deleted must not lock the user out of paying again.
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var firstSession = await CompleteAsync(s, first);
        s.Sim.SetSubscriptionStatus(firstSession.SubscriptionId, SubscriptionStatus.Canceled);

        var result = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);

        result.SessionId.Should().StartWith("cs_test_sim_");
        var row = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == firstSession.SubscriptionId);
        row.Status.Should().Be(SubscriptionStatus.Canceled);
        row.EndedAt.Should().NotBeNull();
        (await s.Db.SubscriptionHistories.AsNoTracking().SingleAsync(h => h.EventType == "stale_subscription_closed"))
            .UserSubscriptionId.Should().Be(row.Id);
    }

    [Fact]
    public async Task CreateCheckout_WithOnlyEndedStripeRows_OrALiveAdminGrant_Proceeds()
    {
        var s = await ArrangeAsync();
        var ended = StripeRow(s.User, "sub_s03_ended", "pro", SubscriptionStatus.Canceled);
        ended.EndedAt = DateTime.UtcNow.AddDays(-3);
        var endedButLiveStatus = StripeRow(s.User, "sub_s03_ended_2", "basic", SubscriptionStatus.Active);
        endedButLiveStatus.EndedAt = DateTime.UtcNow.AddDays(-1);
        s.Db.UserSubscriptions.AddRange(ended, endedButLiveStatus, AdminGrant(s.User, "pro"));
        await s.Db.SaveChangesAsync();

        var result = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);

        result.SessionId.Should().StartWith("cs_test_sim_", "an admin grant is superseded by a paid checkout (S02), not a reason to refuse it");
    }

    [Fact]
    public async Task CreateCheckout_AnotherUsersLiveSubscription_DoesNotBlockThisUser()
    {
        var s = await ArrangeAsync();
        var other = await StripeSimulatorSmokeTests.SeedUserAsync(s.Db);
        s.Db.UserSubscriptions.Add(StripeRow(other, "sub_s03_other", "pro", SubscriptionStatus.Active));
        await s.Db.SaveChangesAsync();

        var result = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);

        result.SessionId.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public async Task Controller_CreateCheckoutSession_ForASubscriber_Answers409SubscriptionExists()
    {
        var s = await ArrangeAsync();
        await CompleteAsync(s, await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl));
        var controller = Controller(s);

        var response = await controller.CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = "enterprise",
            SuccessUrl = SuccessUrl,
            CancelUrl = CancelUrl,
        });

        var conflict = response.Result.Should().BeOfType<ConflictObjectResult>().Subject;
        conflict.StatusCode.Should().Be(StatusCodes.Status409Conflict);
        var body = conflict.Value.Should().BeOfType<ApiResponse<CheckoutSessionResult>>().Subject;
        body.Success.Should().BeFalse();
        body.Error!.Code.Should().Be("SUBSCRIPTION_EXISTS");
        body.Error.Details.Should().Be(new CheckoutSubscriptionExistsDetails("pro", "active", "enterprise"));
        s.Sim.Sessions.Should().HaveCount(1, "only the first, paid checkout session was ever created");

        // The wire shape the SPA reads: error.code and error.details.currentPlanId.
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        json.RootElement.GetProperty("error").GetProperty("code").GetString().Should().Be("SUBSCRIPTION_EXISTS");
        json.RootElement.GetProperty("error").GetProperty("details").GetProperty("currentPlanId").GetString().Should().Be("pro");
    }

    [Fact]
    public async Task Controller_CreateCheckoutSession_ForANonSubscriber_StillCreatesTheSession()
    {
        var s = await ArrangeAsync();

        var response = await Controller(s).CreateCheckoutSession(new CreateCheckoutSessionRequest
        {
            PlanId = "pro",
            SuccessUrl = SuccessUrl,
            CancelUrl = CancelUrl,
        });

        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        ok.Value.Should().BeOfType<ApiResponse<CheckoutSessionResult>>().Which.Data!.SessionId.Should().StartWith("cs_test_sim_");
    }

    // ------------------------------------------------------------------
    // Two completions (the race the guard cannot stop)
    // ------------------------------------------------------------------

    [Fact]
    public async Task TwoSessionsOpenedBeforeEitherCompleted_KeepTheFirstRecorded_AndCancelTheSecondWithProration()
    {
        var s = await ArrangeAsync();
        // Both sessions exist before either is paid — the guard saw no live row either time.
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);

        var firstSession = await CompleteAsync(s, first);
        var secondSession = await CompleteAsync(s, second);

        // Exactly one live row: the first (older) subscription.
        var live = await s.Db.UserSubscriptions.AsNoTracking()
            .Where(r => r.UserId == s.User.Id).LiveSubscriptions().ToListAsync();
        var kept = live.Should().ContainSingle().Subject;
        kept.StripeSubscriptionId.Should().Be(firstSession.SubscriptionId);
        kept.PlanId.Should().Be("pro");
        (await s.Db.UserSubscriptions.CountAsync(r => r.StripeSubscriptionId == secondSession.SubscriptionId))
            .Should().Be(0, "the duplicate never becomes a row anything reads as the user's subscription");

        // The newer subscription was cancelled at Stripe, prorated and invoiced now.
        var cancel = s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().ContainSingle().Subject;
        cancel.Path.Should().Be($"/v1/subscriptions/{secondSession.SubscriptionId}");
        cancel.Param("prorate").Should().BeEquivalentTo("true");
        cancel.Param("invoice_now").Should().BeEquivalentTo("true");
        StripeFixtures.Parse<StripeSubscription>(s.Sim.SubscriptionJson(secondSession.SubscriptionId))
            .Status.Should().Be("canceled");
        StripeFixtures.Parse<StripeSubscription>(s.Sim.SubscriptionJson(firstSession.SubscriptionId))
            .Status.Should().Be("active", "the kept subscription is untouched");

        // History on the kept row, and the user is told.
        var history = await s.Db.SubscriptionHistories.AsNoTracking()
            .Where(h => h.EventType == "duplicate_subscription_canceled").ToListAsync();
        var entry = history.Should().ContainSingle().Subject;
        entry.UserSubscriptionId.Should().Be(kept.Id);
        entry.PreviousPlanId.Should().Be("pro");
        entry.NewPlanId.Should().Be("pro", "the user's plan did not change");
        entry.Metadata.Should().Contain(secondSession.SubscriptionId).And.Contain(secondSession.Id);
        s.Notifications.Verify(n => n.SendInAppSystemNotificationAsync(
            s.User.Id,
            It.Is<string>(t => t.Contains("Duplicate subscription")),
            It.Is<string>(b => b.Contains("Pro") && b.Contains("Enterprise") && b.Contains("Change Plan")),
            "/app/billing",
            It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task DuplicateCompletion_Redelivered_IsIdempotent()
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        await CompleteAsync(s, first);
        var duplicate = await CompleteAsync(s, second);

        await s.Checkout.HandleCheckoutSessionCompletedAsync(duplicate);
        await s.Checkout.HandleCheckoutSessionCompletedAsync(duplicate);

        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().ContainSingle(
            "Stripe already reports the duplicate cancelled; it is not cancelled twice");
        (await s.Db.SubscriptionHistories.CountAsync(h => h.EventType == "duplicate_subscription_canceled")).Should().Be(1);
        (await s.Db.UserSubscriptions.Where(r => r.UserId == s.User.Id).LiveSubscriptions().CountAsync()).Should().Be(1);
        s.Notifications.Verify(n => n.SendInAppSystemNotificationAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task FirstCompletion_Redelivered_AfterTheDuplicateWasResolved_StillUpdatesItsOwnRow()
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var firstSession = await CompleteAsync(s, first);
        await CompleteAsync(s, second);

        await s.Checkout.HandleCheckoutSessionCompletedAsync(firstSession);

        var rows = await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).ToListAsync();
        rows.Should().ContainSingle().Which.StripeSubscriptionId.Should().Be(firstSession.SubscriptionId);
        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().ContainSingle(
            "a redelivered completion of the KEPT subscription is never treated as a duplicate of itself");
    }

    [Fact]
    public async Task DuplicateAlreadyCancelledAtStripe_IsRecordedWithoutASecondCancel()
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        await CompleteAsync(s, first);
        var payload = s.Sim.CompleteCheckout(second.SessionId);
        var secondSession = Parse(payload);
        s.Sim.SetSubscriptionStatus(secondSession.SubscriptionId, SubscriptionStatus.Canceled); // e.g. the user cancelled it in the portal

        await s.Checkout.HandleCheckoutSessionCompletedAsync(secondSession);

        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().BeEmpty();
        (await s.Db.SubscriptionHistories.CountAsync(h => h.EventType == "duplicate_subscription_canceled")).Should().Be(1);
        (await s.Db.UserSubscriptions.Where(r => r.UserId == s.User.Id).LiveSubscriptions().CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task RecordedSubscriptionEndedAtStripe_ButNotLocally_IsClosed_AndTheNewOneKept()
    {
        // A missed customer.subscription.deleted leaves the recorded row looking live. Keeping it
        // and cancelling the new, paid subscription would leave the user with nothing.
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var firstSession = await CompleteAsync(s, first);
        s.Sim.SetSubscriptionStatus(firstSession.SubscriptionId, SubscriptionStatus.Canceled); // webhook never arrived

        var secondSession = await CompleteAsync(s, second);

        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().BeEmpty();
        var rows = await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).OrderBy(r => r.Id).ToListAsync();
        rows.Should().HaveCount(2);
        rows[0].StripeSubscriptionId.Should().Be(firstSession.SubscriptionId);
        rows[0].Status.Should().Be(SubscriptionStatus.Canceled);
        rows[0].EndedAt.Should().NotBeNull();
        rows[1].StripeSubscriptionId.Should().Be(secondSession.SubscriptionId);
        rows[1].PlanId.Should().Be("enterprise");
        (await s.Db.UserSubscriptions.Where(r => r.UserId == s.User.Id).LiveSubscriptions().CountAsync()).Should().Be(1);
        (await s.Db.SubscriptionHistories.CountAsync(h => h.EventType == "stale_subscription_closed")).Should().Be(1);
        s.Notifications.Verify(n => n.SendInAppSystemNotificationAsync(
            It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task StripeErrorWhileCheckingTheRecordedSubscription_Propagates_AndNothingIsCancelledOrWritten()
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var firstSession = await CompleteAsync(s, first);
        var secondSession = Parse(s.Sim.CompleteCheckout(second.SessionId));
        s.Sim.Handler.Override(HttpMethod.Get, "/v1/subscriptions/{id}", r => r.Route("id") == firstSession.SubscriptionId
            ? new FakeStripeResponse(System.Net.HttpStatusCode.BadRequest, StripeFixtures.Error("api_key_expired", "Expired API Key provided"))
            : null);
        var historiesBefore = await s.Db.SubscriptionHistories.CountAsync();

        var act = () => s.Checkout.HandleCheckoutSessionCompletedAsync(secondSession);

        await act.Should().ThrowAsync<StripeException>("an unverifiable kept subscription is retried, not guessed at");
        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().BeEmpty();
        (await s.Db.SubscriptionHistories.CountAsync()).Should().Be(historiesBefore);
        (await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).LiveSubscriptions().SingleAsync())
            .StripeSubscriptionId.Should().Be(firstSession.SubscriptionId);
    }

    [Fact]
    public async Task RecordedRowWithNoStripeId_CannotBeTheKeptSubscription()
    {
        var s = await ArrangeAsync();
        // The guard would refuse checkout while this row exists, so the session predates it.
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var broken = StripeRow(s.User, "", "pro", SubscriptionStatus.Active);
        s.Db.UserSubscriptions.Add(broken);
        await s.Db.SaveChangesAsync();

        var session = await CompleteAsync(s, created);

        s.Sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().BeEmpty();
        (await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).LiveSubscriptions().SingleAsync())
            .StripeSubscriptionId.Should().Be(session.SubscriptionId);
        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == broken.Id)).EndedAt.Should().NotBeNull();
    }

    // ------------------------------------------------------------------

    private sealed record Scenario(
        StripeSimulator Sim,
        SailboatNexusContext Db,
        User User,
        SubscriptionCheckoutService Checkout,
        SubscriptionStripeContext Context,
        Mock<ITransactionalEmailService> Notifications);

    private static async Task<Scenario> ArrangeAsync()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var cache = new Mock<ICacheService>().Object;
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            new ConfigurationBuilder().Build(),
            sim.Settings,
            sim.Client,
            db,
            cache);
        var notifications = new Mock<ITransactionalEmailService>();
        notifications
            .Setup(n => n.SendInAppSystemNotificationAsync(It.IsAny<int>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<string>()))
            .ReturnsAsync(true);
        var checkout = new SubscriptionCheckoutService(
            NullLogger<SubscriptionCheckoutService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            cache,
            new Mock<IMetricsService>().Object,
            context,
            notifications.Object);
        return new Scenario(sim, db, user, checkout, context, notifications);
    }

    private static async Task<Session> CompleteAsync(Scenario s, CheckoutSessionResult created)
    {
        var session = Parse(s.Sim.CompleteCheckout(created.SessionId));
        await s.Checkout.HandleCheckoutSessionCompletedAsync(session);
        return session;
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
            new Mock<ISubscriptionLifecycleService>().Object,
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

    private static UserSubscription AdminGrant(User user, string planId) => new()
    {
        AspNetUserId = user.AspNetUserId,
        UserId = user.Id,
        PlanId = planId,
        Status = SubscriptionStatus.Active,
        CurrentPeriodStart = DateTime.UtcNow.AddDays(-1),
        CurrentPeriodEnd = DateTime.UtcNow.AddMonths(1),
        // S12 (FIND-105): a complimentary grant carries no Stripe ids.
        StripeSubscriptionId = null,
        StripeCustomerId = null,
        StripePriceId = null,
        Source = SubscriptionSource.AdminGrant,
        CreatedAt = DateTime.UtcNow.AddDays(-1),
    };

    private static UserSubscription StripeRow(User user, string stripeSubscriptionId, string planId, string status) => new()
    {
        AspNetUserId = user.AspNetUserId,
        UserId = user.Id,
        PlanId = planId,
        Status = status,
        CurrentPeriodStart = DateTime.UtcNow.AddDays(-10),
        CurrentPeriodEnd = DateTime.UtcNow.AddDays(20),
        StripeSubscriptionId = stripeSubscriptionId,
        StripeCustomerId = $"cus_{stripeSubscriptionId}",
        StripePriceId = $"price_{planId}",
        Source = SubscriptionSource.Stripe,
        CreatedAt = DateTime.UtcNow.AddDays(-10),
    };
}
