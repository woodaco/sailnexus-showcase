using System.Security.Claims;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Billing;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Services;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S07 (FIND-099): the checkout success page's verify-session tells the truth. The session is
/// matched to the subscription it created (<c>session.SubscriptionId</c>), not to the customer;
/// before the webhook records it the answer is 200 <c>pending</c> with the plan being activated,
/// never 403 and never the upgrader's previous plan. Real controller + real checkout service
/// against the Stripe simulator.
/// </summary>
public sealed class CheckoutSuccessVerificationTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task NewSubscriber_PaidBeforeTheWebhook_IsPending_WithThePlanBeingActivated()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        s.Sim.CompleteCheckout(created.SessionId); // paid at Stripe; webhook not delivered yet

        var dto = Ok(await Controller(s, s.User).VerifySession(created.SessionId));

        dto.State.Should().Be(CheckoutVerificationState.Pending);
        dto.PlanId.Should().Be("pro", "the plan the session is activating, from the session the app created");
        dto.SessionId.Should().Be(created.SessionId);
        dto.CurrentPeriodEnd.Should().BeNull("nothing is recorded yet");
        dto.StripeSubscriptionId.Should().BeNull();
    }

    [Fact]
    public async Task NewSubscriber_AfterTheWebhook_IsConfirmed_FromTheRowThisCheckoutCreated()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var session = await CompleteAsync(s, created);

        var dto = Ok(await Controller(s, s.User).VerifySession(created.SessionId));

        dto.State.Should().Be(CheckoutVerificationState.Confirmed);
        dto.PlanId.Should().Be("pro");
        dto.Status.Should().Be(SubscriptionStatus.Active);
        dto.StripeSubscriptionId.Should().Be(session.SubscriptionId);
        dto.CurrentPeriodEnd.Should().BeAfter(DateTime.UtcNow);
    }

    [Fact]
    public async Task Upgrader_BeforeTheWebhook_IsPendingOnTheNewPlan_NotTheOldRowForTheSameCustomer()
    {
        // The old lookup matched (UserId, session.CustomerId) and returned the previous Pro row.
        var s = await ArrangeAsync();
        var first = await CompleteAsync(s, await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl));
        s.Sim.SetSubscriptionStatus(first.SubscriptionId, SubscriptionStatus.Canceled);
        var upgrade = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var paidEvent = s.Sim.CompleteCheckout(upgrade.SessionId); // delivered later
        (await s.Db.UserSubscriptions.AnyAsync(r => r.UserId == s.User.Id && r.StripeCustomerId == first.CustomerId))
            .Should().BeTrue("precondition: a row for the same Stripe customer exists");

        var pending = Ok(await Controller(s, s.User).VerifySession(upgrade.SessionId));

        pending.State.Should().Be(CheckoutVerificationState.Pending);
        pending.PlanId.Should().Be("enterprise");
        pending.StripeSubscriptionId.Should().NotBe(first.SubscriptionId);

        await s.Checkout.HandleCheckoutSessionCompletedAsync(Parse(paidEvent));
        var confirmed = Ok(await Controller(s, s.User).VerifySession(upgrade.SessionId));

        confirmed.State.Should().Be(CheckoutVerificationState.Confirmed);
        confirmed.PlanId.Should().Be("enterprise");
        confirmed.StripeSubscriptionId.Should().NotBe(first.SubscriptionId);
    }

    [Fact]
    public async Task SecondCheckout_ResolvedAsADuplicate_ReportsDuplicate_WithTheKeptPlan()
    {
        var s = await ArrangeAsync();
        var first = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var second = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);
        var kept = await CompleteAsync(s, first);
        await CompleteAsync(s, second);

        var dto = Ok(await Controller(s, s.User).VerifySession(second.SessionId));

        dto.State.Should().Be(CheckoutVerificationState.Duplicate);
        dto.PlanId.Should().Be("pro", "the subscription that was kept");
        dto.StripeSubscriptionId.Should().Be(kept.SubscriptionId);
    }

    [Fact]
    public async Task AnotherUsersSession_Is404_LikeAnUnknownOne_EvenBeforeTheirWebhook()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        s.Sim.CompleteCheckout(created.SessionId);
        var intruder = await StripeSimulatorSmokeTests.SeedUserAsync(s.Db);

        var response = await Controller(s, intruder).VerifySession(created.SessionId);

        response.Result.Should().BeOfType<NotFoundObjectResult>(
            "a guessed session id must not reveal that it exists or which plan it bought");
    }

    [Fact]
    public async Task AnotherUsersSession_StampedForThem_IsNotReopenedByASharedCustomer()
    {
        // The user_id stamp wins: a customer match never overrides a stamp naming someone else.
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        s.Sim.CompleteCheckout(created.SessionId);
        var intruder = await StripeSimulatorSmokeTests.SeedUserAsync(s.Db);
        intruder.StripeCustomerId = s.Sim.Sessions[created.SessionId].CustomerId;
        await s.Db.SaveChangesAsync();

        var response = await Controller(s, intruder).VerifySession(created.SessionId);

        response.Result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task UnpaidSession_Is409()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);

        var response = await Controller(s, s.User).VerifySession(created.SessionId);

        response.Result.Should().BeOfType<ConflictObjectResult>();
    }

    [Fact]
    public async Task UnknownSession_Is404()
    {
        var s = await ArrangeAsync();

        var response = await Controller(s, s.User).VerifySession("cs_test_sim_missing");

        response.Result.Should().BeOfType<NotFoundObjectResult>();
    }

    [Fact]
    public async Task PendingAnswer_OnTheWire_CarriesStateAndPlanId()
    {
        var s = await ArrangeAsync();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        s.Sim.CompleteCheckout(created.SessionId);

        var response = await Controller(s, s.User).VerifySession(created.SessionId);

        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        using var json = JsonDocument.Parse(JsonSerializer.Serialize(ok.Value, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        var data = json.RootElement.GetProperty("data");
        data.GetProperty("state").GetString().Should().Be("pending");
        data.GetProperty("planId").GetString().Should().Be("pro");
    }

    // ------------------------------------------------------------------

    private sealed record Scenario(StripeSimulator Sim, SailboatNexusContext Db, User User, SubscriptionCheckoutService Checkout, SubscriptionStripeContext Context);

    private static async Task<Scenario> ArrangeAsync()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        return new Scenario(sim, db, user, checkout, context);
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

    private static CheckoutVerificationDto Ok(ActionResult<ApiResponse<CheckoutVerificationDto>> response)
    {
        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        var body = ok.Value.Should().BeOfType<ApiResponse<CheckoutVerificationDto>>().Subject;
        body.Success.Should().BeTrue();
        return body.Data!;
    }

    private static BillingController Controller(Scenario s, User caller)
    {
        var users = new Mock<IUserService>();
        users.Setup(u => u.GetUserIdAsync(caller.AspNetUserId, It.IsAny<CancellationToken>())).ReturnsAsync(caller.Id);
        var controller = new BillingController(
            new Mock<IStripeWebhookHandler>().Object,
            users.Object,
            s.Context,
            s.Db,
            NullLogger<BillingController>.Instance);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(
                    new[] { new Claim(ClaimTypes.NameIdentifier, caller.AspNetUserId) }, "test")),
            },
        };
        return controller;
    }
}
