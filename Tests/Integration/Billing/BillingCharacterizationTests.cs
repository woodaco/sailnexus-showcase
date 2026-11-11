using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Stripe;
using Stripe.Checkout;
using Xunit;
using Xunit.Abstractions;
using StripeSubscription = Stripe.Subscription;

namespace SailNexus.Tests.Integration.Billing;

/// <summary>
/// Phase 3 characterization of billing (F6).
///
/// <c>CURRENT_*</c> tests pin today's behaviour. Each carries a comment stating the intended
/// behaviour per docs/history/BAR.md, so the fix slice flips the assertion.
///
/// There is no Stripe HTTP seam yet (B0 / S01 is a later slice). The pins sit on the app's own seams:
/// <list type="bullet">
///   <item>Service pins construct the REAL <see cref="SubscriptionCheckoutService"/> over an in-memory
///   <see cref="SailboatNexusContext"/>, with <see cref="ISubscriptionStripeContext"/> mocked and the Stripe.net
///   service objects (<see cref="SubscriptionService"/>, <see cref="SessionService"/>) mocked through their
///   virtual methods. No network.</item>
///   <item>HTTP pins run through <see cref="BillingCharacterizationFactory"/>: a test-owned webhook secret,
///   a verifiable <see cref="ISubscriptionCheckoutService"/> mock, a controllable Stripe context mock and the
///   REAL <see cref="SubscriptionLifecycleService"/>. Webhook requests carry a real
///   <c>Stripe-Signature</c> (<c>t=ts,v1=hex(HMACSHA256(secret, "ts.body"))</c>).</item>
/// </list>
///
/// Runs in-process (in-memory EF, mocked externals) — no docker stack.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class BillingCharacterizationTests : IClassFixture<BillingCharacterizationFactory>, IAsyncLifetime
{
    private readonly BillingCharacterizationFactory _factory;
    private readonly ITestOutputHelper _output;

    public BillingCharacterizationTests(BillingCharacterizationFactory factory, ITestOutputHelper output)
    {
        _factory = factory;
        _output = output;
    }

    public async Task InitializeAsync()
    {
        await _factory.SeedTestDataAsync();
        _factory.ResetMocks();
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // ============================================================
    // FIND-095 — checkout.session.completed queries the unmapped IsActive
    // ============================================================

    [Fact]
    public async Task FIXED_HandleCheckoutSessionCompleted_RecordsTheEntitledStripeRow_FIND095()
    {
        // FIND-095 (fixed by S02): the handler resolves its row with translatable queries (by
        // StripeSubscriptionId, then the user's live Stripe row via UserSubscriptionQueries) and records the paid
        // checkout. It used to reference the computed, unmapped UserSubscription.IsActive, so EF threw before any
        // row was written and the webhook answered 500 forever.
        await using var db = CreateInMemoryContext();
        var user = await SeedDomainUserAsync(db, "w3-095");

        var stripe = new Mock<ISubscriptionStripeContext>();
        var subscriptions = new Mock<SubscriptionService>();
        subscriptions
            .Setup(s => s.GetAsync("sub_w3_095", It.IsAny<SubscriptionGetOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildStripeSubscription("sub_w3_095", "cus_w3_095", "price_w3_095_pro"));
        stripe.SetupGet(s => s.Subscriptions).Returns(subscriptions.Object);

        var service = CreateCheckoutService(db, stripe);
        var session = new Session
        {
            Id = "cs_w3_095",
            SubscriptionId = "sub_w3_095",
            CustomerId = "cus_w3_095",
            Metadata = new Dictionary<string, string>
            {
                ["user_id"] = user.Id.ToString(),
                ["plan_id"] = "pro",
            },
        };

        await service.HandleCheckoutSessionCompletedAsync(session);

        var row = (await db.UserSubscriptions.ToListAsync()).Should().ContainSingle().Subject;
        row.UserId.Should().Be(user.Id);
        row.StripeSubscriptionId.Should().Be("sub_w3_095");
        row.Source.Should().Be(SubscriptionSource.Stripe);
        row.PlanId.Should().Be("pro");
        row.IsActive.Should().BeTrue();
        (await db.SubscriptionHistories.CountAsync()).Should().Be(1, "one checkout_completed history row");
    }

    [Fact]
    public void FIXED_SqlServerTranslation_OfTheSharedSubscriptionPredicates_FIND095()
    {
        // FIND-095 (fixed by S02): the checkout-completed row lookups compile on the production SQL Server
        // provider. ToQueryString compiles without opening a connection ("Server=none" is never dialled).
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseSqlServer("Server=none")
            .Options;
        using var db = new SailboatNexusContext(options);
        const int userId = 42;

        var active = db.UserSubscriptions.Where(s => s.UserId == userId).ActiveSubscriptions().ToQueryString();
        var live = db.UserSubscriptions
            .Where(s => s.UserId == userId && s.Source == SubscriptionSource.Stripe)
            .LiveSubscriptions()
            .ToQueryString();
        _output.WriteLine(active);
        _output.WriteLine(live);

        active.Should().Contain("[CurrentPeriodEnd]").And.Contain("N'trialing'");
        live.Should().Contain("[EndedAt] IS NULL").And.Contain("N'past_due'");
    }

    // ============================================================
    // Webhook controller (FIND-106 / NEW-F6-15 idempotency surface)
    // ============================================================

    [Fact]
    public async Task FIXED_Webhook_SignedDeliveryWithoutCsrfPair_ReachesTheHandler_FIND110()
    {
        // FIND-110 (fixed by S02, BAR F6 B0): Stripe never sends the SPA's XSRF cookie/header pair. A correctly
        // signed delivery with no pair now passes the CSRF layer (exact POST /api/subscription/webhook exemption in
        // Program.cs) and is verified and dispatched. It used to be answered 403 CSRF_VALIDATION_FAILED before the
        // controller ran, so no paid checkout was ever recorded from a webhook.
        var payload = BuildEventJson("evt_w3_csrf", "checkout.session.completed",
            """{"id":"cs_w3_csrf","object":"checkout.session","metadata":{}}""");
        using var stripeLike = _factory.CreateClient();

        var response = await PostWebhookAsync(stripeLike, payload, Sign(payload));
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "a cookie-less signed delivery is verified and dispatched (body: {0})", raw);
        raw.Should().NotContain("CSRF_VALIDATION_FAILED");
        _factory.CheckoutService.Verify(s => s.HandleCheckoutSessionCompletedAsync(It.Is<Session>(x => x.Id == "cs_w3_csrf")), Times.Once);
        (await _factory.IsEventMarkedProcessedAsync("evt_w3_csrf")).Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_Webhook_UnsignedDeliveryWithoutCsrfPair_IsRejectedBySignatureCheck_401_FIND110()
    {
        // The CSRF exemption is valid only because the signature stays mandatory: with no pair, an unsigned
        // delivery now reaches the controller and is refused there (401), not waved through.
        var payload = BuildEventJson("evt_w3_csrf_nosig", "checkout.session.completed",
            """{"id":"cs_w3_csrf_nosig","object":"checkout.session","metadata":{}}""");
        using var stripeLike = _factory.CreateClient();

        var response = await PostWebhookAsync(stripeLike, payload, signature: null);
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "body: {0}", raw);
        raw.Should().NotContain("CSRF_VALIDATION_FAILED");
        _factory.CheckoutService.Verify(s => s.HandleCheckoutSessionCompletedAsync(It.IsAny<Session>()), Times.Never);
        (await _factory.IsEventMarkedProcessedAsync("evt_w3_csrf_nosig")).Should().BeFalse();
    }

    [Fact]
    public async Task FIXED_Webhook_ForgedDeliveryWithoutCsrfPair_IsRejectedBySignatureCheck_400_FIND110()
    {
        var payload = BuildEventJson("evt_w3_csrf_forged", "checkout.session.completed",
            """{"id":"cs_w3_csrf_forged","object":"checkout.session","metadata":{}}""");
        using var stripeLike = _factory.CreateClient();
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var forged = $"t={ts},v1={HmacHex("whsec_w3_wrong_secret", $"{ts}.{payload}")}";

        var response = await PostWebhookAsync(stripeLike, payload, forged);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "body: {0}", await response.Content.ReadAsStringAsync());
        _factory.CheckoutService.Verify(s => s.HandleCheckoutSessionCompletedAsync(It.IsAny<Session>()), Times.Never);
        (await _factory.IsEventMarkedProcessedAsync("evt_w3_csrf_forged")).Should().BeFalse();
    }

    [Theory]
    [InlineData("/api/subscription/cancel")]
    [InlineData("/api/subscription/create-checkout-session")]
    [InlineData("/api/subscription/webhook/replay")]
    [InlineData("/api/subscription/webhooks")]
    public async Task FIXED_OtherPostsWithoutCsrfPair_AreStill403Csrf_FIND110(string path)
    {
        // Contrast: the exemption is exact. Sibling and child routes of the webhook, sent by a signed-in browser
        // session (bearer present, XSRF pair missing) with a Stripe-looking signature, are still CSRF-gated.
        using var client = _factory.CreateAuthenticatedClient();
        client.DefaultRequestHeaders.Remove("Cookie");
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        var payload = BuildEventJson("evt_w3_contrast", "checkout.session.completed", """{"id":"cs_w3_contrast","object":"checkout.session"}""");
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Stripe-Signature", Sign(payload));

        var response = await client.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "body: {0}", raw);
        raw.Should().Contain("CSRF_VALIDATION_FAILED");
    }

    [Fact]
    public async Task FIXED_Webhook_OtherMethodWithoutCsrfPair_IsStill403Csrf_FIND110()
    {
        using var client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, "/api/subscription/webhook")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };

        var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "body: {0}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CURRENT_Webhook_MissingSignature_Is401_FIND106()
    {
        // Intended (BAR): unsigned deliveries are rejected before any secret handling. CURRENT: 401, which already
        // matches that intent — this pins the status code so the webhook rework (S01/S04) keeps it.
        var payload = BuildEventJson("evt_w3_nosig", "customer.w3_unknown", """{"id":"cus_w3","object":"customer"}""");
        using var client = CsrfClient();

        var response = await PostWebhookAsync(client, payload, signature: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "body: {0}", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task CURRENT_Webhook_BadSignature_Is400_FIND106()
    {
        // Intended (BAR): a forged signature is rejected and nothing is dispatched. CURRENT: 400 "Invalid signature".
        var payload = BuildEventJson("evt_w3_badsig", "checkout.session.completed",
            """{"id":"cs_w3_badsig","object":"checkout.session","metadata":{}}""");
        using var client = CsrfClient();
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var forged = $"t={ts},v1={HmacHex("whsec_w3_wrong_secret", $"{ts}.{payload}")}";

        var response = await PostWebhookAsync(client, payload, forged);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, "body: {0}", await response.Content.ReadAsStringAsync());
        _factory.CheckoutService.Verify(s => s.HandleCheckoutSessionCompletedAsync(It.IsAny<Session>()), Times.Never);
    }

    [Fact]
    public async Task CURRENT_Webhook_ValidSignatureUnknownEventType_Is200_FIND106()
    {
        // Intended (BAR): unknown event types are acknowledged (200) so Stripe stops retrying. CURRENT: 200.
        var payload = BuildEventJson("evt_w3_unknown", "customer.w3_unknown", """{"id":"cus_w3","object":"customer"}""");
        using var client = CsrfClient();

        var response = await PostWebhookAsync(client, payload, Sign(payload));

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await _factory.IsEventMarkedProcessedAsync("evt_w3_unknown")).Should().BeTrue("unknown events are marked processed");
    }

    [Fact]
    public async Task CURRENT_Webhook_SameEventIdTwice_HandlerInvokedOnce_FIND106()
    {
        // BAR / NEW-F6-15 (S04): a replayed event is a no-op — handler runs once, both deliveries 200. Handler work
        // and the processed marker now commit in one transaction (StripeWebhookProcessor; the atomicity and the
        // concurrent-replay key guard are pinned in Tests/Unit/Billing/Stripe/WebhookSyncAtomicTests).
        var payload = BuildEventJson("evt_w3_dup", "checkout.session.completed",
            """{"id":"cs_w3_dup","object":"checkout.session","metadata":{}}""");
        using var client = CsrfClient();

        var first = await PostWebhookAsync(client, payload, Sign(payload));
        var second = await PostWebhookAsync(client, payload, Sign(payload));

        first.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await first.Content.ReadAsStringAsync());
        second.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await second.Content.ReadAsStringAsync());
        _factory.CheckoutService.Verify(s => s.HandleCheckoutSessionCompletedAsync(It.Is<Session>(x => x.Id == "cs_w3_dup")), Times.Once);
    }

    // ============================================================
    // FIND-083 — no one-live-subscription guard at checkout creation
    // ============================================================

    [Fact]
    public async Task FIXED_CreateCheckoutSession_UserWithActiveStripeRow_IsRefused_FIND083()
    {
        // FIND-083 (fixed by S03): creating checkout while an active/trialing/past_due/unpaid Stripe subscription
        // exists is refused (SubscriptionExistsException -> 409 SUBSCRIPTION_EXISTS) and Stripe is never called.
        // It used to create a second session whose subscription billed beside the first.
        await using var db = CreateInMemoryContext();
        var user = await SeedDomainUserAsync(db, "w3-083");
        db.UserSubscriptions.Add(StripeRow(user, "sub_w3_083_live", "pro", SubscriptionStatus.Active));
        await db.SaveChangesAsync();

        var (stripe, sessions) = CheckoutCreatingStripeContext("cs_w3_083");
        var subscriptions = new Mock<SubscriptionService>();
        subscriptions
            .Setup(s => s.GetAsync("sub_w3_083_live", It.IsAny<SubscriptionGetOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildStripeSubscription("sub_w3_083_live", "cus_w3_083", "price_w3_083_pro"));
        stripe.SetupGet(s => s.Subscriptions).Returns(subscriptions.Object);
        var service = CreateCheckoutService(db, stripe);

        var act = () => service.CreateCheckoutSessionAsync(user.Id, "enterprise", "https://app.test/success", "https://app.test/cancel");

        (await act.Should().ThrowAsync<SubscriptionExistsException>()).Which.CurrentPlanId.Should().Be("pro");
        sessions.Verify(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()), Times.Never);
        stripe.Verify(s => s.GetOrCreateStripeCustomerAsync(It.IsAny<User>()), Times.Never);
    }

    // ============================================================
    // FIND-104 (NEW-F6-19) — internal $0 plan is purchasable
    // ============================================================

    [Fact]
    public async Task FIXED_CreateCheckoutSession_InternalTestPlan_IsRefusedAsNotPurchasable_FIND104()
    {
        // FIND-104 (fixed by S06): checkout accepts only public paid plans; `test-favorites-limit-50` is an
        // E2E fixture plan outside the public catalog and is refused (PLAN_NOT_PURCHASABLE) before any Stripe call.
        await using var db = CreateInMemoryContext();
        var user = await SeedDomainUserAsync(db, "w3-104");
        var (stripe, sessions) = CheckoutCreatingStripeContext("cs_w3_104");
        var service = CreateCheckoutService(db, stripe);

        var act = () => service.CreateCheckoutSessionAsync(user.Id, "test-favorites-limit-50", "https://app.test/success", "https://app.test/cancel");

        (await act.Should().ThrowAsync<PlanNotPurchasableException>()).Which.PlanId.Should().Be("test-favorites-limit-50");
        sessions.Verify(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()), Times.Never);
        stripe.Verify(s => s.GetOrCreateStripeCustomerAsync(It.IsAny<User>()), Times.Never);
    }

    // ============================================================
    // FIND-101 (NEW-F6-07) — past_due reads as Free
    // ============================================================

    [Fact]
    public async Task FIXED_SubscriptionStatus_PastDueProRow_InsideGrace_ReportsProPlanAndPastDue_FIND101()
    {
        // FIND-101 (fixed by S08): past_due is a visible, recoverable state. Inside the grace window
        // (Subscription:PastDueGraceDays from the first failure) /status reports the paid plan with
        // pastDue=true and graceEndsAt; it used to report plan "free" the moment a renewal failed.
        var aspNetUserId = Guid.NewGuid().ToString();
        var user = await _factory.SeedIdentityAndDomainUserAsync(aspNetUserId);
        var row = StripeRow(user, "sub_w3_101", "pro", SubscriptionStatus.PastDue);
        row.PastDueGraceEndsAt = DateTime.UtcNow.AddDays(5);
        await _factory.AddSubscriptionAsync(row);

        using var client = _factory.CreateAuthenticatedClient(aspNetUserId, user.Email);
        var response = await client.GetAsync("/api/subscription/status");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        data.GetProperty("plan").GetString().Should().Be("pro", "the grace window keeps the plan (body: {0})", raw);
        data.GetProperty("pastDue").GetBoolean().Should().BeTrue();
        data.GetProperty("pastDuePlan").GetString().Should().Be("pro");
        data.GetProperty("graceEndsAt").GetString().Should().NotBeNullOrEmpty();
    }

    // ============================================================
    // FIND-102 (NEW-F6-06) — payment methods parse the GUID user id as int
    // ============================================================

    [Fact]
    public async Task FIXED_PortalSession_GuidUser_OpensThePortalForTheSubscriptionRowsCustomer_FIND102()
    {
        // FIND-102 (fixed by S09): the payment-method endpoints int.TryParse'd the GUID AspNetUserId and never
        // found a customer. They are gone; POST /api/billing/portal-session resolves the customer from the
        // caller's own Stripe-backed subscription row (keyed by AspNetUserId) and opens the Stripe-hosted portal.
        // The legacy domain User.StripeCustomerId is a decoy.
        _factory.StripeConfigured = true;
        var aspNetUserId = Guid.NewGuid().ToString();
        var user = await _factory.SeedIdentityAndDomainUserAsync(aspNetUserId, stripeCustomerId: "cus_w3_102_legacy");
        await _factory.AddSubscriptionAsync(new UserSubscription
        {
            AspNetUserId = aspNetUserId,
            UserId = user.Id,
            StripeSubscriptionId = "sub_w3_102",
            StripeCustomerId = "cus_w3_102",
            StripePriceId = "price_w3_102",
            PlanId = "pro",
            Status = SubscriptionStatus.Active,
            Source = SubscriptionSource.Stripe,
            CurrentPeriodStart = DateTime.UtcNow.AddDays(-1),
            CurrentPeriodEnd = DateTime.UtcNow.AddDays(29),
            CreatedAt = DateTime.UtcNow,
        });
        Stripe.BillingPortal.SessionCreateOptions? sent = null;
        _factory.PortalSessions
            .Setup(s => s.CreateAsync(It.IsAny<Stripe.BillingPortal.SessionCreateOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()))
            .Callback((Stripe.BillingPortal.SessionCreateOptions o, RequestOptions _, CancellationToken _) => sent = o)
            .ReturnsAsync(new Stripe.BillingPortal.Session { Id = "bps_w3_102", Url = "https://billing.stripe.test/p/session/bps_w3_102" });

        using var client = _factory.CreateAuthenticatedClient(aspNetUserId, $"{aspNetUserId}@test.local");
        using var gone = await client.GetAsync("/api/subscription/payment-methods");
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound, "the card-list endpoint no longer exists");

        var response = await client.PostAsync("/api/billing/portal-session",
            new StringContent("{\"returnUrl\":\"http://localhost:3456/app/billing\"}", Encoding.UTF8, "application/json"));
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        sent.Should().NotBeNull();
        sent!.Customer.Should().Be("cus_w3_102");
        sent.ReturnUrl.Should().Be("http://localhost:3456/app/billing");
        using var body = JsonDocument.Parse(raw);
        body.RootElement.GetProperty("data").GetProperty("url").GetString()
            .Should().Be("https://billing.stripe.test/p/session/bps_w3_102");
    }

    // ============================================================
    // FIND-105 — admin plan change overwrites a live Stripe row, unaudited
    // ============================================================

    [Fact]
    public async Task FIXED_AdminUpdateUserPlan_StripeRow_Is409_RowUntouched_RefusalAudited_FIND105()
    {
        // FIND-105 (fixed by S12): an admin grant never rewrites a live Stripe row. It used to overwrite the
        // Source=stripe row's PlanId in place (Stripe kept billing the old price) and wrote no audit row; it now
        // answers 409 STRIPE_SUBSCRIPTION_ACTIVE, leaves the row as Stripe wrote it, and audits the refusal.
        var aspNetUserId = Guid.NewGuid().ToString();
        var user = await _factory.SeedIdentityAndDomainUserAsync(aspNetUserId);
        await _factory.AddSubscriptionAsync(StripeRow(user, "sub_w3_105_real", "pro", SubscriptionStatus.Active));
        var auditRowsBefore = await _factory.CountAdminAuditRowsAsync();

        using var admin = _factory.CreateAdminClient();
        var response = await admin.PutAsJsonAsync($"/api/admin/subscriptions/users/{aspNetUserId}/plan", new { planId = "enterprise" });
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Conflict, "body: {0}", raw);
        raw.Should().Contain("STRIPE_SUBSCRIPTION_ACTIVE");
        var rows = await _factory.GetSubscriptionsAsync(user.Id);
        rows.Should().ContainSingle("no complimentary row is added beside the paid subscription");
        rows[0].PlanId.Should().Be("pro");
        rows[0].Source.Should().Be(SubscriptionSource.Stripe);
        rows[0].StripeSubscriptionId.Should().Be("sub_w3_105_real");
        (await _factory.CountAdminAuditRowsAsync()).Should().Be(auditRowsBefore + 1, "the refused grant is audited");
    }

    // ============================================================
    // FIND-099 (NEW-F6-04) — verify-session races the webhook
    // ============================================================

    [Fact]
    public async Task FIXED_VerifySession_NewSubscriberBeforeWebhookWritesRow_Is200Pending_FIND099()
    {
        // FIND-099 (fixed by S07): the Stripe session is complete + paid but no UserSubscriptions row exists yet.
        // verify-session used to answer 403 (it matched (UserId, session.CustomerId) and found nothing); it now
        // answers 200 {state:"pending"} with the plan the session is activating, and the success page polls.
        var aspNetUserId = Guid.NewGuid().ToString();
        var user = await _factory.SeedIdentityAndDomainUserAsync(aspNetUserId);
        _factory.StripeConfigured = true;
        SetupPaidSession("cs_w3_099", user.Id, "cus_w3_099_new", "sub_w3_099_new", "pro");

        using var client = _factory.CreateAuthenticatedClient(aspNetUserId, $"{aspNetUserId}@test.local");
        var response = await client.GetAsync("/api/billing/verify-session/cs_w3_099");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        var data = JsonDocument.Parse(raw).RootElement.GetProperty("data");
        data.GetProperty("state").GetString().Should().Be("pending");
        data.GetProperty("planId").GetString().Should().Be("pro");
    }

    [Fact]
    public async Task FIXED_VerifySession_UpgraderBeforeWebhook_IsPendingOnTheNewPlan_NotTheOldRow_FIND099()
    {
        // FIND-099 (fixed by S07): an upgrader already has a row for the same Stripe customer. The customer
        // match used to return that OLD row, so the page celebrated the previous plan. The row is now matched
        // on session.SubscriptionId.
        var aspNetUserId = Guid.NewGuid().ToString();
        var user = await _factory.SeedIdentityAndDomainUserAsync(aspNetUserId, "cus_w3_099u");
        await _factory.AddSubscriptionAsync(new UserSubscription
        {
            AspNetUserId = aspNetUserId,
            UserId = user.Id,
            StripeSubscriptionId = "sub_w3_099u_old",
            StripeCustomerId = "cus_w3_099u",
            StripePriceId = "price_basic",
            PlanId = "basic",
            Status = SubscriptionStatus.Canceled,
            CurrentPeriodStart = DateTime.UtcNow.AddDays(-40),
            CurrentPeriodEnd = DateTime.UtcNow.AddDays(-10),
            EndedAt = DateTime.UtcNow.AddDays(-10),
            Source = SubscriptionSource.Stripe,
        });
        _factory.StripeConfigured = true;
        SetupPaidSession("cs_w3_099u", user.Id, "cus_w3_099u", "sub_w3_099u_new", "enterprise");

        using var client = _factory.CreateAuthenticatedClient(aspNetUserId, $"{aspNetUserId}@test.local");
        var pending = await client.GetAsync("/api/billing/verify-session/cs_w3_099u");
        var pendingRaw = await pending.Content.ReadAsStringAsync();

        pending.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", pendingRaw);
        var pendingData = JsonDocument.Parse(pendingRaw).RootElement.GetProperty("data");
        pendingData.GetProperty("state").GetString().Should().Be("pending");
        pendingData.GetProperty("planId").GetString().Should().Be("enterprise", "not the old basic row");

        await _factory.AddSubscriptionAsync(new UserSubscription
        {
            AspNetUserId = aspNetUserId,
            UserId = user.Id,
            StripeSubscriptionId = "sub_w3_099u_new",
            StripeCustomerId = "cus_w3_099u",
            StripePriceId = "price_enterprise",
            PlanId = "enterprise",
            Status = SubscriptionStatus.Active,
            CurrentPeriodStart = DateTime.UtcNow,
            CurrentPeriodEnd = DateTime.UtcNow.AddMonths(1),
            Source = SubscriptionSource.Stripe,
        });

        var confirmed = await client.GetAsync("/api/billing/verify-session/cs_w3_099u");
        var confirmedRaw = await confirmed.Content.ReadAsStringAsync();

        confirmed.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", confirmedRaw);
        var confirmedData = JsonDocument.Parse(confirmedRaw).RootElement.GetProperty("data");
        confirmedData.GetProperty("state").GetString().Should().Be("confirmed");
        confirmedData.GetProperty("planId").GetString().Should().Be("enterprise");
        confirmedData.GetProperty("stripeSubscriptionId").GetString().Should().Be("sub_w3_099u_new");
    }

    [Fact]
    public async Task FIXED_VerifySession_AnotherUsersSession_Is404_FIND099()
    {
        // S07: a session stamped for another user answers exactly like an unknown one.
        var ownerAspNetId = Guid.NewGuid().ToString();
        var owner = await _factory.SeedIdentityAndDomainUserAsync(ownerAspNetId);
        var intruderAspNetId = Guid.NewGuid().ToString();
        await _factory.SeedIdentityAndDomainUserAsync(intruderAspNetId);
        _factory.StripeConfigured = true;
        SetupPaidSession("cs_w3_099x", owner.Id, "cus_w3_099x", "sub_w3_099x", "pro");

        using var client = _factory.CreateAuthenticatedClient(intruderAspNetId, $"{intruderAspNetId}@test.local");
        var response = await client.GetAsync("/api/billing/verify-session/cs_w3_099x");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, "body: {0}", await response.Content.ReadAsStringAsync());
    }

    private void SetupPaidSession(string sessionId, int userId, string customerId, string subscriptionId, string planId) =>
        _factory.CheckoutSessions
            .Setup(s => s.GetAsync(sessionId, It.IsAny<SessionGetOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Session
            {
                Id = sessionId,
                CustomerId = customerId,
                SubscriptionId = subscriptionId,
                Status = "complete",
                PaymentStatus = "paid",
                Metadata = new Dictionary<string, string>
                {
                    ["user_id"] = userId.ToString(),
                    ["plan_id"] = planId,
                    ["interval"] = "month",
                },
            });

    // ============================================================
    // FIND-106 (NEW-F6-15) — subscription.updated never syncs PlanId
    // ============================================================

    [Fact]
    public async Task FIXED_HandleSubscriptionUpdated_NewPrice_SyncsPlanId_FIND106()
    {
        // FIND-106 (fixed by S04): customer.subscription.updated maps the new price to a catalog plan and syncs
        // PlanId. It used to sync StripePriceId only, leaving PlanId at the checkout-time value.
        await using var db = CreateInMemoryContext();
        var user = await SeedDomainUserAsync(db, "w3-106");
        db.UserSubscriptions.Add(StripeRow(user, "sub_w3_106", "pro", SubscriptionStatus.Active, priceId: "price_w3_106_pro"));
        await db.SaveChangesAsync();

        var stripe = new Mock<ISubscriptionStripeContext>();
        stripe.Setup(s => s.ResolvePlanIdForPriceAsync("price_w3_106_enterprise", It.IsAny<string?>())).ReturnsAsync("enterprise");
        var service = CreateCheckoutService(db, stripe);

        await service.HandleSubscriptionUpdatedAsync(BuildStripeSubscription("sub_w3_106", "cus_w3_106", "price_w3_106_enterprise"));

        var row = await db.UserSubscriptions.AsNoTracking().SingleAsync(s => s.StripeSubscriptionId == "sub_w3_106");
        row.StripePriceId.Should().Be("price_w3_106_enterprise", "the price id is synced");
        row.PlanId.Should().Be("enterprise", "the plan follows the price");
    }

    [Fact]
    public async Task FIXED_HandleSubscriptionUpdated_UnknownPrice_KeepsPlanId_FIND106()
    {
        // FIND-106 (S04): a price that maps to no catalog plan is logged and counted, and PlanId is left alone.
        await using var db = CreateInMemoryContext();
        var user = await SeedDomainUserAsync(db, "w3-106u");
        db.UserSubscriptions.Add(StripeRow(user, "sub_w3_106u", "pro", SubscriptionStatus.Active, priceId: "price_w3_106u_pro"));
        await db.SaveChangesAsync();

        var stripe = new Mock<ISubscriptionStripeContext>();
        stripe.Setup(s => s.ResolvePlanIdForPriceAsync(It.IsAny<string>(), It.IsAny<string?>())).ReturnsAsync((string?)null);
        var service = CreateCheckoutService(db, stripe);

        await service.HandleSubscriptionUpdatedAsync(BuildStripeSubscription("sub_w3_106u", "cus_w3_106u", "price_w3_106u_mystery"));

        var row = await db.UserSubscriptions.AsNoTracking().SingleAsync(s => s.StripeSubscriptionId == "sub_w3_106u");
        row.PlanId.Should().Be("pro");
    }

    // ============================================================
    // Helpers
    // ============================================================

    private static SailboatNexusContext CreateInMemoryContext()
    {
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase($"W3Billing_{Guid.NewGuid():N}")
            .ConfigureWarnings(w => w.Ignore(InMemoryEventId.TransactionIgnoredWarning))
            .Options;
        return new SailboatNexusContext(options);
    }

    private static async Task<User> SeedDomainUserAsync(SailboatNexusContext db, string prefix)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@test.local";
        var user = new User
        {
            AspNetUserId = Guid.NewGuid().ToString(),
            Email = email,
            DisplayName = email,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private static UserSubscription StripeRow(User user, string stripeSubscriptionId, string planId, string status, string? priceId = null) => new()
    {
        AspNetUserId = user.AspNetUserId,
        UserId = user.Id,
        StripeSubscriptionId = stripeSubscriptionId,
        StripeCustomerId = $"cus_{stripeSubscriptionId}",
        StripePriceId = priceId ?? $"price_{planId}",
        PlanId = planId,
        Status = status,
        CurrentPeriodStart = DateTime.UtcNow.AddDays(-10),
        CurrentPeriodEnd = DateTime.UtcNow.AddDays(20),
        Source = SubscriptionSource.Stripe,
    };

    private static StripeSubscription BuildStripeSubscription(string id, string customerId, string priceId) => new()
    {
        Id = id,
        CustomerId = customerId,
        Status = "active",
        CurrentPeriodStart = DateTime.UtcNow.AddDays(-1),
        CurrentPeriodEnd = DateTime.UtcNow.AddDays(29),
        Items = new StripeList<SubscriptionItem>
        {
            Data = new List<SubscriptionItem>
            {
                new() { Price = new Price { Id = priceId, Recurring = new PriceRecurring { Interval = "month" } } },
            },
        },
    };

    private static SubscriptionCheckoutService CreateCheckoutService(SailboatNexusContext db, Mock<ISubscriptionStripeContext> stripe) =>
        new(
            NullLogger<SubscriptionCheckoutService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<ICacheService>().Object,
            new Mock<IMetricsService>().Object,
            stripe.Object,
            new Mock<ITransactionalEmailService>().Object);

    private static (Mock<ISubscriptionStripeContext> Stripe, Mock<SessionService> Sessions) CheckoutCreatingStripeContext(string sessionId)
    {
        var stripe = new Mock<ISubscriptionStripeContext>();
        stripe.Setup(s => s.GetOrCreateStripeCustomerAsync(It.IsAny<User>()))
            .ReturnsAsync((User u) => new Customer { Id = $"cus_w3_{u.Id}" });
        stripe.Setup(s => s.GetStripePriceIdAsync(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((string planId, string _) => $"price_w3_{planId}");
        var sessions = new Mock<SessionService>();
        sessions.Setup(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), It.IsAny<RequestOptions>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Session { Id = sessionId, Url = $"https://checkout.stripe.test/{sessionId}" });
        stripe.SetupGet(s => s.CheckoutSessions).Returns(sessions.Object);
        return (stripe, sessions);
    }

    private HttpClient CsrfClient()
    {
        // Attach a valid double-submit pair so the CSRF middleware is not what answers — only the
        // controller's signature handling is under test.
        var client = _factory.CreateClient();
        var csrf = CsrfDoubleSubmit.GenerateToken();
        client.DefaultRequestHeaders.Add("Cookie", $"XSRF-TOKEN={csrf}");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf);
        return client;
    }

    private static string BuildEventJson(string eventId, string type, string dataObjectJson) =>
        "{\"id\":\"" + eventId + "\",\"object\":\"event\",\"api_version\":\"" + StripeConfiguration.ApiVersion
        + "\",\"created\":" + DateTimeOffset.UtcNow.ToUnixTimeSeconds()
        + ",\"livemode\":false,\"pending_webhooks\":1,\"request\":{\"id\":null,\"idempotency_key\":null},\"type\":\"" + type
        + "\",\"data\":{\"object\":" + dataObjectJson + "}}";

    private static string Sign(string payload)
    {
        var ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        return $"t={ts},v1={HmacHex(BillingCharacterizationFactory.WebhookSecret, $"{ts}.{payload}")}";
    }

    private static string HmacHex(string secret, string signedPayload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(signedPayload))).ToLowerInvariant();
    }

    private static async Task<HttpResponseMessage> PostWebhookAsync(HttpClient client, string payload, string? signature)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/subscription/webhook")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        if (signature is not null)
        {
            request.Headers.TryAddWithoutValidation("Stripe-Signature", signature);
        }
        return await client.SendAsync(request);
    }
}

/// <summary>
/// Factory for the W3 billing characterization tests. On top of <see cref="TestWebApplicationFactory"/>:
/// <list type="number">
///   <item>Overlays a test-owned <c>Stripe:WebhookSecret</c> on the merged configuration (no real secret is read).</item>
///   <item>Replaces <see cref="ISubscriptionCheckoutService"/> with a verifiable mock (<see cref="CheckoutService"/>).</item>
///   <item>Replaces <see cref="ISubscriptionStripeContext"/> with a mock whose <c>IsStripeConfigured</c> and
///   <c>CheckoutSessions</c> each test controls.</item>
///   <item>Registers the REAL <see cref="SubscriptionLifecycleService"/> so /status runs production lookup logic.</item>
/// </list>
/// </summary>
public sealed class BillingCharacterizationFactory : TestWebApplicationFactory
{
    public const string WebhookSecret = "whsec_w3_billing_characterization_test_secret";

    public Mock<ISubscriptionCheckoutService> CheckoutService { get; } = new();

    public Mock<SessionService> CheckoutSessions { get; private set; } = new();

    public Mock<Stripe.BillingPortal.SessionService> PortalSessions { get; private set; } = new();

    public bool StripeConfigured { get; set; }

    private readonly Mock<ISubscriptionStripeContext> _stripeContext = new();

    public BillingCharacterizationFactory()
    {
        _stripeContext.SetupGet(s => s.IsStripeConfigured).Returns(() => StripeConfigured);
        _stripeContext.SetupGet(s => s.StripeWebhookSecret).Returns(string.Empty);
        _stripeContext.SetupGet(s => s.CacheTimeout).Returns(TimeSpan.FromMinutes(15));
        _stripeContext.SetupGet(s => s.CheckoutSessions).Returns(() => CheckoutSessions.Object);
        _stripeContext.SetupGet(s => s.BillingPortalSessions).Returns(() => PortalSessions.Object);
    }

    public void ResetMocks()
    {
        CheckoutService.Reset();
        CheckoutSessions = new Mock<SessionService>();
        PortalSessions = new Mock<Stripe.BillingPortal.SessionService>();
        StripeConfigured = false;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            var existing = services.Last(d => d.ServiceType == typeof(IConfiguration)).ImplementationInstance as IConfiguration;
            existing.Should().NotBeNull("the base factory registers a merged IConfiguration instance");
            var merged = new ConfigurationBuilder()
                .AddConfiguration(existing!)
                .AddInMemoryCollection(new Dictionary<string, string?> { ["Stripe:WebhookSecret"] = WebhookSecret })
                .Build();
            Replace<IConfiguration>(services);
            services.AddSingleton<IConfiguration>(merged);

            Replace<ISubscriptionCheckoutService>(services);
            services.AddSingleton(CheckoutService.Object);

            Replace<ISubscriptionStripeContext>(services);
            services.AddSingleton(_stripeContext.Object);

            // [RequiresBilling] asks IBillingAvailability; it follows the same switch as the context mock.
            Replace<IBillingAvailability>(services);
            var availability = new Mock<IBillingAvailability>();
            availability.SetupGet(a => a.IsAvailable).Returns(() => StripeConfigured);
            services.AddSingleton(availability.Object);

            Replace<ISubscriptionLifecycleService>(services);
            services.AddScoped<ISubscriptionLifecycleService, SubscriptionLifecycleService>();
        });
    }

    private static void Replace<T>(IServiceCollection services)
    {
        foreach (var descriptor in services.Where(d => d.ServiceType == typeof(T)).ToList())
        {
            services.Remove(descriptor);
        }
    }

    public async Task<User> SeedIdentityAndDomainUserAsync(string aspNetUserId, string? stripeCustomerId = null)
    {
        var email = $"{aspNetUserId}@test.local";
        await EnsureIdentityUserAsync(aspNetUserId, email);
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var user = new User
        {
            AspNetUserId = aspNetUserId,
            Email = email,
            DisplayName = email,
            IsActive = true,
            CreatedDate = DateTime.UtcNow,
            StripeCustomerId = stripeCustomerId,
        };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    public async Task AddSubscriptionAsync(UserSubscription subscription)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        db.UserSubscriptions.Add(subscription);
        await db.SaveChangesAsync();
    }

    public async Task<List<UserSubscription>> GetSubscriptionsAsync(int userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        return await db.UserSubscriptions.AsNoTracking().Where(s => s.UserId == userId).ToListAsync();
    }

    public async Task<int> CountAdminAuditRowsAsync()
    {
        using var scope = Services.CreateScope();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        return await identityDb.AdminAuditLogs.CountAsync();
    }

    public async Task<bool> IsEventMarkedProcessedAsync(string eventId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        return await db.ProcessedStripeEvents.AsNoTracking().AnyAsync(e => e.EventId == eventId);
    }
}
