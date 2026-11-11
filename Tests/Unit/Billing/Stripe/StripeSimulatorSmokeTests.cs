using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;
using StripeSubscription = Stripe.Subscription;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S01 smoke: the REAL subscription stack (SubscriptionStripeContext +
/// SubscriptionCheckoutService) runs a whole checkout against the simulator —
/// create checkout → customer pays → signed <c>checkout.session.completed</c>
/// verified by the production verifier → handler — with no network.
///
/// S02 (FIND-095) made the handler's row lookup translatable, so the smoke now
/// ends in "one entitled Stripe row for the paying user". The same flow over
/// HTTP, with a cookie-less Stripe-shaped delivery (FIND-110, fixed by S02), is
/// StripeSimulatorHostTests.Smoke_CheckoutThenSignedCompletion_OverHttp_RecordsTheEntitledStripeRow.
/// </summary>
public sealed class StripeSimulatorSmokeTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task Smoke_CreateCheckout_SignedCompletion_RunsOfflineThroughTheInjectedClient()
    {
        var sim = new StripeSimulator();
        await using var db = CreateDb();
        var user = await SeedUserAsync(db);
        var (context, checkout) = CreateStack(sim, db);

        // 1. Create checkout: customer + price resolution + session, all through the fake.
        var result = await checkout.CreateCheckoutSessionAsync(user.Id, "pro", SuccessUrl, CancelUrl);

        result.SessionId.Should().StartWith("cs_test_sim_");
        result.Url.Should().Be($"https://checkout.stripe.test/c/pay/{result.SessionId}");
        var create = sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Should().ContainSingle().Subject;
        create.Param("mode").Should().Be("subscription");
        create.Param("line_items[0][price]").Should().Be(StripeSimulator.PriceId("pro"));
        create.Param("metadata[user_id]").Should().Be(user.Id.ToString());
        create.Param("metadata[plan_id]").Should().Be("pro");
        create.Param("subscription_data[metadata][user_id]").Should().Be(user.Id.ToString());
        create.Param("success_url").Should().Be(SuccessUrl + "?session_id={CHECKOUT_SESSION_ID}");
        var customer = sim.Handler.RequestsTo(HttpMethod.Post, "/v1/customers").Should().ContainSingle().Subject;
        customer.Param("email").Should().Be(user.Email);
        customer.Param("metadata[user_id]").Should().Be(user.Id.ToString());
        create.Param("customer").Should().StartWith("cus_sim_");

        // Every call carried the injected client's key — not a process-global one.
        sim.Handler.Requests.Should().OnlyContain(r => r.BearerKey == StripeSimulator.ApiKey);

        // 2. The customer pays; Stripe delivers a signed checkout.session.completed.
        var payload = sim.CompleteCheckout(result.SessionId, eventId: "evt_s01_smoke");
        var signature = StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret);

        // 3. The production verifier (the controller's exact call) accepts it.
        var stripeEvent = EventUtility.ConstructEvent(payload, signature, StripeSimulator.WebhookSecret);
        stripeEvent.Type.Should().Be("checkout.session.completed");
        var session = stripeEvent.Data.Object.Should().BeOfType<Session>().Subject;
        session.Id.Should().Be(result.SessionId);
        session.SubscriptionId.Should().StartWith("sub_sim_");
        session.Metadata.Should().Contain("user_id", user.Id.ToString()).And.Contain("plan_id", "pro");

        // 4. The handler fetches the subscription through the injected client …
        var handle = () => checkout.HandleCheckoutSessionCompletedAsync(session);

        // … and records the entitled row (FIND-095, fixed by S02: the row lookup
        // used to reference the unmapped IsActive and throw before writing).
        await handle.Should().NotThrowAsync();
        sim.Handler.RequestsTo(HttpMethod.Get, $"/v1/subscriptions/{session.SubscriptionId}").Should().ContainSingle(
            "the Stripe lookup ran through the simulator");
        var row = (await db.UserSubscriptions.ToListAsync()).Should().ContainSingle().Subject;
        row.UserId.Should().Be(user.Id);
        row.Source.Should().Be(Models.Subscription.SubscriptionSource.Stripe);
        row.PlanId.Should().Be("pro");
        row.Status.Should().Be("active");
        row.StripeSubscriptionId.Should().Be(session.SubscriptionId);
        row.StripeCustomerId.Should().Be(create.Param("customer"));
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro"));
        row.IsActive.Should().BeTrue();

        sim.Handler.Unmatched.Should().BeEmpty("the flow made no Stripe call the simulator does not model");
        context.IsStripeConfigured.Should().BeTrue();
    }

    [Fact]
    public async Task Simulator_SubscriptionFixture_DeserialisesIntoTheShapeTheHandlersRead()
    {
        var sim = new StripeSimulator();
        await using var db = CreateDb();
        var user = await SeedUserAsync(db);
        var (context, checkout) = CreateStack(sim, db);
        var created = await checkout.CreateCheckoutSessionAsync(user.Id, "enterprise", SuccessUrl, CancelUrl);
        var completed = EventUtility.ParseEvent(sim.CompleteCheckout(created.SessionId));
        var subscriptionId = ((Session)completed.Data.Object).SubscriptionId;

        // Through the same Stripe.net service the handlers use.
        StripeSubscription sub = await context.Subscriptions.GetAsync(subscriptionId);

        sub.Status.Should().Be("active");
        sub.CustomerId.Should().StartWith("cus_sim_");
        sub.Items.Data.Should().ContainSingle();
        sub.Items.Data[0].Price.Id.Should().Be(StripeSimulator.PriceId("enterprise"));
        sub.Items.Data[0].Price.UnitAmount.Should().Be(9900);
        sub.Items.Data[0].Price.Recurring.Interval.Should().Be("month");
        sub.CurrentPeriodEnd.Should().BeAfter(sub.CurrentPeriodStart);
        sub.Metadata.Should().Contain("plan_id", "enterprise");
    }

    [Fact]
    public async Task Simulator_UnknownResource_SurfacesAsStripeException()
    {
        var sim = new StripeSimulator();
        var subscriptions = new SubscriptionService(sim.Client);

        var act = () => subscriptions.GetAsync("sub_does_not_exist");

        var thrown = await act.Should().ThrowAsync<StripeException>();
        thrown.Which.StripeError.Code.Should().Be("resource_missing");
        sim.Handler.Unmatched.Should().BeEmpty();
    }

    [Fact]
    public async Task FakeHandler_UnroutedCall_IsRecordedAndFailsLoudly()
    {
        var handler = new FakeStripeHandler();
        var refunds = new RefundService(StripeFixtures.CreateClient(handler));

        var act = () => refunds.CreateAsync(new RefundCreateOptions { PaymentIntent = "pi_x" });

        (await act.Should().ThrowAsync<StripeException>())
            .Which.StripeError.Code.Should().Be("fake_route_missing");
        handler.Unmatched.Should().ContainSingle().Which.ToString().Should().Be("POST /v1/refunds");
        handler.Unmatched[0].Param("payment_intent").Should().Be("pi_x");
    }

    // ------------------------------------------------------------------
    // Webhook signer ↔ production verifier
    // ------------------------------------------------------------------

    [Fact]
    public void Signer_MatchesStripesScheme_AndTheVerifierAcceptsIt()
    {
        var payload = StripeWebhookSigner.BuildEvent("customer.created", """{"id":"cus_sig","object":"customer"}""", "evt_sig");
        var at = DateTimeOffset.UtcNow;

        var header = StripeWebhookSigner.Sign(payload, "whsec_sig", at);

        header.Should().Be($"t={at.ToUnixTimeSeconds()},v1={StripeWebhookSigner.Hmac("whsec_sig", $"{at.ToUnixTimeSeconds()}.{payload}")}");
        header.Should().MatchRegex("^t=[0-9]+,v1=[0-9a-f]{64}$");
        var evt = EventUtility.ConstructEvent(payload, header, "whsec_sig");
        evt.Id.Should().Be("evt_sig");
        evt.Data.Object.Should().BeOfType<Customer>().Which.Id.Should().Be("cus_sig");
    }

    [Fact]
    public void Signer_WrongSecret_IsRejectedByTheVerifier()
    {
        var payload = StripeWebhookSigner.BuildEvent("customer.created", """{"id":"cus_sig","object":"customer"}""");

        var act = () => EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, "whsec_forged"), "whsec_sig");

        act.Should().Throw<StripeException>();
    }

    [Fact]
    public void Signer_StaleTimestamp_IsRejectedByTheVerifier()
    {
        var payload = StripeWebhookSigner.BuildEvent("customer.created", """{"id":"cus_sig","object":"customer"}""");
        var stale = StripeWebhookSigner.Sign(payload, "whsec_sig", DateTimeOffset.UtcNow.AddMinutes(-10));

        var act = () => EventUtility.ConstructEvent(payload, stale, "whsec_sig");

        act.Should().Throw<StripeException>("Stripe's default tolerance is 300 seconds");
    }

    [Fact]
    public void Signer_TamperedBody_IsRejectedByTheVerifier()
    {
        var payload = StripeWebhookSigner.BuildEvent("customer.created", """{"id":"cus_sig","object":"customer"}""");
        var header = StripeWebhookSigner.Sign(payload, "whsec_sig");

        var act = () => EventUtility.ConstructEvent(payload.Replace("cus_sig", "cus_evil"), header, "whsec_sig");

        act.Should().Throw<StripeException>();
    }

    // ------------------------------------------------------------------
    // Fixtures
    // ------------------------------------------------------------------

    [Fact]
    public void Fixtures_AreAllEmbedded()
    {
        StripeFixtures.Names.Should().BeEquivalentTo(
            "billing_portal_session", "checkout_session", "customer", "error", "event", "invoice", "list", "price", "product",
            "subscription", "subscription_schedule");
    }

    [Fact]
    public void Fixture_WithAMissingToken_RefusesToRender()
    {
        var act = () => StripeFixtures.Render("customer", ("id", "cus_x"));

        act.Should().Throw<InvalidOperationException>().WithMessage("*created*email*");
    }

    [Fact]
    public void Fixtures_RenderIntoTheStripeNetModels()
    {
        var sim = new StripeSimulator();
        var customer = StripeFixtures.Parse<Customer>(StripeFixtures.Render("customer",
            ("id", "cus_fx"), ("created", DateTimeOffset.UtcNow), ("email", "a+b@test.local"), ("name", "A \"B\""),
            ("metadata", StripeFixtures.Json(new Dictionary<string, string> { ["user_id"] = "7" }))));
        customer.Email.Should().Be("a+b@test.local");
        customer.Name.Should().Be("A \"B\"");
        customer.Metadata["user_id"].Should().Be("7");

        var invoiceId = sim.AddInvoice("cus_fx", "a@test.local", "open", 2900, 0, attemptCount: 2);
        var invoices = new InvoiceService(sim.Client).List(new InvoiceListOptions { Status = "open" });
        var invoice = invoices.Data.Should().ContainSingle().Subject;
        invoice.Id.Should().Be(invoiceId);
        invoice.AmountDue.Should().Be(2900);
        invoice.AttemptCount.Should().Be(2);
        invoice.CustomerId.Should().Be("cus_fx");
        invoice.StatusTransitions.PaidAt.Should().BeNull();
    }

    // ------------------------------------------------------------------

    internal static (SubscriptionStripeContext Context, SubscriptionCheckoutService Checkout) CreateStack(
        StripeSimulator sim, SailboatNexusContext db)
    {
        var configuration = new ConfigurationBuilder().Build();
        var cache = new Mock<ICacheService>().Object;
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            configuration,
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
            new Mock<ITransactionalEmailService>().Object);
        return (context, checkout);
    }

    internal static SailboatNexusContext CreateDb() => new(
        new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"S01Stripe_{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options);

    internal static async Task<User> SeedUserAsync(SailboatNexusContext db)
    {
        var email = $"s01-{Guid.NewGuid():N}@test.local";
        var user = new User
        {
            AspNetUserId = Guid.NewGuid().ToString(),
            Email = email,
            DisplayName = email,
            FirstName = "Sim",
            LastName = "Payer",
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }
}
