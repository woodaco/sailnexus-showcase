using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Controllers.Admin;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S02 review: after an admin grant is superseded by a paid checkout the user has
/// TWO rows — the ended grant (no Stripe customer since S12, older Id) and the
/// paid Stripe row. Every reader that talks to Stripe about "the user's customer",
/// and the admin plan endpoint, must resolve the Stripe / live row, not whichever
/// row happens to come first. Each test fails on the pre-review code.
/// </summary>
public sealed class GrantThenCheckoutReadersTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task BillingHistory_AfterGrantThenCheckout_ListsTheStripeCustomersInvoices()
    {
        var s = await GrantThenCheckoutAsync();
        var paid = s.Sim.AddInvoice(s.StripeRow.StripeCustomerId!, s.User.Email!, "paid", 2900, 2900);
        s.Sim.AddInvoice("cus_someone_else", "other@test.local", "paid", 9900, 9900);

        var history = await BillingService(s).GetBillingHistoryAsync(s.User.Id);

        history.Should().ContainSingle().Which.Id.Should().Be(paid);
        s.Sim.Handler.RequestsTo(HttpMethod.Get, "/v1/invoices").Should().ContainSingle()
            .Which.Param("customer").Should().Be(s.StripeRow.StripeCustomerId,
                "the paid Stripe customer is asked, never the ended grant's admin_ id");
    }

    [Fact]
    public async Task InvoiceDownload_AfterGrantThenCheckout_IsAllowedForTheUsersOwnInvoice()
    {
        var s = await GrantThenCheckoutAsync();
        var invoiceId = s.Sim.AddInvoice(s.StripeRow.StripeCustomerId!, s.User.Email!, "paid", 2900, 2900);

        var bytes = await InvoiceHandler(s).GetInvoiceAsync(s.User.Id, invoiceId);

        bytes.Should().Equal(PdfBytes);
    }

    [Fact]
    public async Task InvoiceDownload_OfAnotherCustomersInvoice_IsStillRefused()
    {
        var s = await GrantThenCheckoutAsync();
        var foreign = s.Sim.AddInvoice("cus_someone_else", "other@test.local", "paid", 9900, 9900);

        var act = () => InvoiceHandler(s).GetInvoiceAsync(s.User.Id, foreign);

        await act.Should().ThrowAsync<UnauthorizedAccessException>();
    }

    [Fact]
    public async Task InvoiceDownload_WithOnlyAnAdminGrant_IsRefused()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });
        var invoiceId = sim.AddInvoice($"admin_{user.AspNetUserId}", user.Email!, "paid", 0, 0);
        var s = new Scenario(sim, db, user, context, checkout, null!, null!);

        var act = () => InvoiceHandler(s).GetInvoiceAsync(user.Id, invoiceId);

        await act.Should().ThrowAsync<UnauthorizedAccessException>(
            "a synthetic admin_ customer is not a Stripe customer the user owns");
    }

    [Fact]
    public async Task SecondCheckout_AfterGrantThenCheckout_ReusesTheStripeCustomer()
    {
        var s = await GrantThenCheckoutAsync();
        // S03: a live Stripe subscription refuses a new checkout, so the paid subscription
        // ends first (cancelled at Stripe, webhook delivered) — the user re-subscribes.
        s.Sim.SetSubscriptionStatus(s.StripeRow.StripeSubscriptionId!, SubscriptionStatus.Canceled);
        await s.Checkout.HandleSubscriptionDeletedAsync((Stripe.Subscription)EventUtility.ParseEvent(
            s.Sim.SubscriptionEvent("customer.subscription.deleted", s.StripeRow.StripeSubscriptionId!)).Data.Object);

        await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "enterprise", SuccessUrl, CancelUrl);

        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/customers").Should().ContainSingle(
            "the existing Stripe customer is reused — no duplicate customer is minted");
        s.Sim.Handler.RequestsTo(HttpMethod.Get, $"/v1/customers/admin_{s.User.AspNetUserId}").Should().BeEmpty();
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/checkout/sessions").Last()
            .Param("customer").Should().Be(s.StripeRow.StripeCustomerId);
    }

    [Fact]
    public async Task AdminUpdatePlan_AfterGrantThenCheckout_RefusesAndNeverResurrectsTheEndedGrant()
    {
        var s = await GrantThenCheckoutAsync();

        var result = await Admin(s.Db).UpdateUserPlan(s.User.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "basic" });

        // S12 (FIND-105): the user pays through Stripe — a grant never rewrites the Stripe row.
        result.Should().BeOfType<ConflictObjectResult>();
        var grant = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == s.EndedGrant.Id);
        grant.Status.Should().Be(SubscriptionStatus.Canceled);
        grant.EndedAt.Should().NotBeNull();
        grant.PlanId.Should().Be("pro");
        var live = await s.Db.UserSubscriptions.AsNoTracking()
            .Where(r => r.UserId == s.User.Id).LiveSubscriptions().ToListAsync();
        live.Should().ContainSingle().Which.Id.Should().Be(s.StripeRow.Id);
        live[0].PlanId.Should().Be("enterprise");
    }

    [Fact]
    public async Task AdminUpdatePlan_WhenOnlyEndedRowsExist_CreatesAFreshGrant()
    {
        var s = await GrantThenCheckoutAsync();
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        paid.Status = SubscriptionStatus.Canceled;
        paid.EndedAt = DateTime.UtcNow.AddDays(-1);
        await s.Db.SaveChangesAsync();

        await Admin(s.Db).UpdateUserPlan(s.User.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "basic" });

        var rows = await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).ToListAsync();
        rows.Should().HaveCount(3);
        rows.Where(r => r.Id != s.EndedGrant.Id && r.Id != s.StripeRow.Id).Should().ContainSingle()
            .Which.Should().Match<UserSubscription>(r =>
                r.Source == SubscriptionSource.AdminGrant && r.PlanId == "basic"
                && r.Status == SubscriptionStatus.Active && r.EndedAt == null);
    }

    [Fact]
    public async Task AdminUserList_AfterGrantThenCheckout_ShowsThePaidPlan()
    {
        var s = await GrantThenCheckoutAsync();
        // Worst case for the old CurrentPeriodStart pick: the ended grant's period started later.
        var grant = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.EndedGrant.Id);
        grant.CurrentPeriodStart = DateTime.UtcNow.AddDays(1);
        await s.Db.SaveChangesAsync();

        var response = await Admin(s.Db).GetUsers();

        var ok = response.Result.Should().BeOfType<OkObjectResult>().Subject;
        var page = ok.Value.Should().BeOfType<ApiResponse<PagedResult<AdminSubscriptionsController.AdminUserSubscriptionDto>>>().Subject;
        page.Data!.Items.Should().ContainSingle(u => u.UserId == s.User.AspNetUserId)
            .Which.Should().Match<AdminSubscriptionsController.AdminUserSubscriptionDto>(u => u.PlanId == "enterprise" && u.Status == SubscriptionStatus.Active);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpcomingBilling_WithOnlyAnAdminGrant_UsesTheGrantAndNeverAsksStripe(bool legacySyntheticIds)
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });
        if (legacySyntheticIds)
        {
            // A grant written before S12 carries the old endpoint's synthetic admin_ ids.
            var row = await db.UserSubscriptions.SingleAsync(r => r.UserId == user.Id);
            row.StripeSubscriptionId = $"admin_{user.Id}_{Guid.NewGuid():N}";
            row.StripeCustomerId = $"admin_{user.AspNetUserId}";
            await db.SaveChangesAsync();
        }
        var grant = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.UserId == user.Id);
        var s = new Scenario(sim, db, user, context, checkout, null!, grant);

        var upcoming = await BillingService(s, Lifecycle(s)).GetUpcomingBillingAsync(user.Id);

        upcoming.NextBillingDate.Should().Be(grant.CurrentPeriodEnd);
        upcoming.Amount.Should().Be(0m);
        upcoming.PlanName.Should().NotBeNullOrEmpty();
        sim.Handler.Requests.Should().BeEmpty(
            "a complimentary grant exists only here: neither its subscription nor its customer is looked up at Stripe");
    }

    [Fact]
    public async Task UpcomingBilling_AfterGrantThenCheckout_AsksStripeAboutThePaidCustomer()
    {
        var s = await GrantThenCheckoutAsync();
        var paid = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == s.StripeRow.Id);

        var upcoming = await BillingService(s, Lifecycle(s)).GetUpcomingBillingAsync(s.User.Id);

        upcoming.NextBillingDate.Should().Be(paid.CurrentPeriodEnd);
        s.Sim.Handler.RequestsTo(HttpMethod.Get, "/v1/invoices/upcoming").Should().ContainSingle()
            .Which.Param("customer").Should().Be(s.StripeRow.StripeCustomerId);
    }

    [Fact]
    public async Task AdminUpdatePlan_OnAnExpiredLiveGrant_RenewsItsPeriod()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });
        var grant = await db.UserSubscriptions.SingleAsync(r => r.UserId == user.Id);
        grant.CurrentPeriodStart = DateTime.UtcNow.AddMonths(-2);
        grant.CurrentPeriodEnd = DateTime.UtcNow.AddDays(-1);
        await db.SaveChangesAsync();
        (await db.UserSubscriptions.Where(r => r.UserId == user.Id).ActiveSubscriptions().AnyAsync())
            .Should().BeFalse("precondition: the grant is live but its period has run out");

        var result = await Admin(db).UpdateUserPlan(user.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });

        result.Should().BeOfType<OkObjectResult>();
        var entitled = await db.UserSubscriptions.AsNoTracking()
            .Where(r => r.UserId == user.Id).ActiveSubscriptions().ToListAsync();
        entitled.Should().ContainSingle().Which.Should().Match<UserSubscription>(r =>
            r.Id == grant.Id && r.PlanId == "pro" && r.CurrentPeriodEnd > DateTime.UtcNow.AddDays(27));
    }

    [Theory]
    [InlineData(SubscriptionStatus.Active)]
    [InlineData(SubscriptionStatus.PastDue)]
    [InlineData(SubscriptionStatus.Unpaid)]
    public async Task AdminUpdatePlan_OnAnExpiredLiveStripeRow_Is409_AndCreatesNoGrant(string status)
    {
        var s = await GrantThenCheckoutAsync();
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        var expiredEnd = DateTime.UtcNow.AddDays(-1);
        paid.Status = status;
        paid.CurrentPeriodEnd = expiredEnd;
        await s.Db.SaveChangesAsync();

        var result = await Admin(s.Db).UpdateUserPlan(s.User.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "basic" });

        // S02 follow-up: a live Stripe row past its period (a late renewal webhook) is still
        // Stripe's — a grant beside it would outrank the paid row once the webhook lands.
        var conflict = result.Should().BeOfType<ConflictObjectResult>().Subject;
        conflict.Value.Should().BeOfType<ApiResponse<object>>()
            .Which.Error!.Code.Should().Be(AdminSubscriptionsController.StripeSubscriptionActiveCode);
        var rows = await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).ToListAsync();
        rows.Should().HaveCount(2, "no grant was created");
        var stripeRow = rows.Single(r => r.Id == s.StripeRow.Id);
        stripeRow.Should().Match<UserSubscription>(r =>
            r.Status == status && r.CurrentPeriodEnd == expiredEnd && r.PlanId == "enterprise");
    }

    [Fact]
    public async Task GrantBesideAnExpiredLiveStripeRow_ThenARenewalWebhook_LeavesTheStripeRowTheOnlyEntitledRow()
    {
        var s = await GrantThenCheckoutAsync();
        var subId = s.StripeRow.StripeSubscriptionId!;
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        paid.CurrentPeriodStart = DateTime.UtcNow.AddMonths(-1).AddDays(-1);
        paid.CurrentPeriodEnd = DateTime.UtcNow.AddDays(-1);
        // The pair the endpoint created before the S02 follow-up: a complimentary grant beside
        // the live Stripe row whose renewal webhook is late. The endpoint now refuses it (above);
        // rows written earlier are healed by the renewal.
        var grant = LegacyGrant(s.User, "pro", DateTime.UtcNow);
        s.Db.UserSubscriptions.Add(grant);
        await s.Db.SaveChangesAsync();
        var lifecycle = Lifecycle(s);
        (await lifecycle.GetUserSubscriptionAsync(s.User.Id))!.Source.Should().Be(SubscriptionSource.AdminGrant,
            "precondition: before the renewal the grant is the entitled row");

        await s.Checkout.HandleSubscriptionUpdatedAsync((Stripe.Subscription)EventUtility.ParseEvent(
            s.Sim.AdvanceToPeriodEnd(subId)).Data.Object);

        var entitled = await s.Db.UserSubscriptions.AsNoTracking()
            .Where(r => r.UserId == s.User.Id).ActiveSubscriptions().ToListAsync();
        entitled.Should().ContainSingle().Which.Id.Should().Be(s.StripeRow.Id);
        var ended = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id);
        ended.Should().Match<UserSubscription>(r => r.Status == SubscriptionStatus.Canceled && r.EndedAt != null);
        (await s.Db.SubscriptionHistories.AsNoTracking()
                .Where(h => h.SubscriptionId == grant.Id && h.EventType == "admin_grant_superseded").CountAsync())
            .Should().Be(1, "ending the grant is recorded");

        var current = await lifecycle.GetUserSubscriptionAsync(s.User.Id);
        current!.Id.Should().Be(subId);
        current.Source.Should().Be(SubscriptionSource.Stripe);

        await lifecycle.UpdateSubscriptionAsync(s.User.Id,
            new UpdateSubscriptionRequest { Metadata = new Dictionary<string, string> { ["note"] = "x" } });
        await lifecycle.CancelSubscriptionAsync(s.User.Id);

        var writes = s.Sim.Handler.Requests.Where(r => r.Method != HttpMethod.Get
            && r.Path.StartsWith("/v1/subscriptions", StringComparison.Ordinal)).ToList();
        writes.Should().HaveCount(2);
        writes.Should().OnlyContain(r => r.Path == $"/v1/subscriptions/{subId}",
            "the plan change and the cancel go to the paid subscription");
        writes[1].Param("cancel_at_period_end").Should().BeEquivalentTo("true");
    }

    [Fact]
    public async Task GrantBesideALapsedStripeRow_ThenAPaidInvoice_EndsTheGrant()
    {
        var s = await GrantThenCheckoutAsync();
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        paid.Status = SubscriptionStatus.Unpaid;
        var grant = LegacyGrant(s.User, "pro", DateTime.UtcNow);
        s.Db.UserSubscriptions.Add(grant);
        await s.Db.SaveChangesAsync();

        await s.Checkout.HandlePaymentSucceededAsync(new Stripe.Invoice
        {
            Id = "in_sim_recovered",
            SubscriptionId = s.StripeRow.StripeSubscriptionId,
        });

        var entitled = await s.Db.UserSubscriptions.AsNoTracking()
            .Where(r => r.UserId == s.User.Id).ActiveSubscriptions().ToListAsync();
        entitled.Should().ContainSingle().Which.Id.Should().Be(s.StripeRow.Id);
        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id)).EndedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task RenewalWebhook_WhileTheStripeRowStaysExpired_LeavesTheGrantAlone()
    {
        var s = await GrantThenCheckoutAsync();
        var subId = s.StripeRow.StripeSubscriptionId!;
        s.Sim.SetSubscriptionStatus(subId, SubscriptionStatus.Unpaid);
        var grant = LegacyGrant(s.User, "pro", DateTime.UtcNow);
        s.Db.UserSubscriptions.Add(grant);
        await s.Db.SaveChangesAsync();

        await s.Checkout.HandleSubscriptionUpdatedAsync((Stripe.Subscription)EventUtility.ParseEvent(
            s.Sim.SubscriptionEvent("customer.subscription.updated", subId)).Data.Object);

        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id)).EndedAt
            .Should().BeNull("an unpaid Stripe row entitles nobody, so the grant is not superseded");
    }

    [Theory]
    [InlineData(SubscriptionStatus.Unpaid)]
    [InlineData(SubscriptionStatus.PastDue)]
    public async Task AdminFree_BesideAStuckStripeRow_EndsTheLeftoverGrant_AndLeavesTheStripeRow(string status)
    {
        // S02 follow-up 2: a grant left beside a Stripe row that no renewal will fix (unpaid, or
        // past_due beyond its grace) is never superseded by a webhook; free must still end it.
        var s = await GrantThenCheckoutAsync();
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        var expiredEnd = DateTime.UtcNow.AddDays(-3);
        var graceEnd = DateTime.UtcNow.AddDays(-1);
        paid.Status = status;
        paid.CurrentPeriodEnd = expiredEnd;
        paid.PastDueGraceEndsAt = status == SubscriptionStatus.PastDue ? graceEnd : null;
        var grant = LegacyGrant(s.User, "pro", DateTime.UtcNow);
        s.Db.UserSubscriptions.Add(grant);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();

        var result = await Admin(s.Db).UpdateUserPlan(s.User.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "free" });

        result.Should().BeOfType<OkObjectResult>().Which.Value.Should().BeOfType<ApiResponse<AdminSubscriptionsController.AdminPlanGrantResultDto>>()
            .Which.Data!.Changed.Should().BeTrue();
        var ended = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id);
        ended.EndedAt.Should().NotBeNull();
        ended.Status.Should().Be(SubscriptionStatus.Canceled);
        var stripeRow = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == s.StripeRow.Id);
        stripeRow.Should().Match<UserSubscription>(r =>
            r.Status == status && r.EndedAt == null && r.PlanId == "enterprise"
            && r.CurrentPeriodEnd == expiredEnd && r.PastDueGraceEndsAt == paid.PastDueGraceEndsAt,
            "ending a grant never touches the Stripe row");
        (await s.Db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == s.User.Id).LiveSubscriptions().ToListAsync())
            .Should().ContainSingle().Which.Id.Should().Be(s.StripeRow.Id);
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscriptions/").Should().BeEmpty();
    }

    [Fact]
    public async Task AdminFree_BesideALiveStripeRow_WithNoGrant_IsStill409()
    {
        var s = await GrantThenCheckoutAsync();

        var result = await Admin(s.Db).UpdateUserPlan(s.User.AspNetUserId,
            new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "free" });

        result.Should().BeOfType<ConflictObjectResult>("with no grant, free would mean ending the paid plan, which is Stripe's");
        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == s.StripeRow.Id))
            .Should().Match<UserSubscription>(r => r.Status == SubscriptionStatus.Active && r.EndedAt == null);
    }

    [Fact]
    public async Task Readers_WhenTwoEntitledRowsShareACreatedAt_AllPickTheHigherId()
    {
        var s = await GrantThenCheckoutAsync();
        var subId = s.StripeRow.StripeSubscriptionId!;
        var paid = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.StripeRow.Id);
        var ended = await s.Db.UserSubscriptions.SingleAsync(r => r.Id == s.EndedGrant.Id);
        // The older (lower Id) grant is live again, with the paid row's CreatedAt: a tie.
        ended.Status = SubscriptionStatus.Active;
        ended.EndedAt = null;
        ended.CanceledAt = null;
        ended.CreatedAt = paid.CreatedAt;
        ended.CurrentPeriodEnd = DateTime.UtcNow.AddDays(10);
        await s.Db.SaveChangesAsync();
        s.Db.ChangeTracker.Clear();
        var lifecycle = Lifecycle(s);

        var enforcement = Enforcement(s);

        var current = await lifecycle.GetUserSubscriptionAsync(s.User.Id);
        var upcoming = await BillingService(s, lifecycle).GetUpcomingBillingAsync(s.User.Id);
        var features = await enforcement.GetPlanFeaturesAsync(s.User.Id);
        var limits = await enforcement.GetLimitsAsync(s.User.Id);
        await lifecycle.CancelSubscriptionAsync(s.User.Id);

        current!.Id.Should().Be(subId, "the tie is broken by Id: the newer row");
        current.PlanId.Should().Be("enterprise");
        upcoming.PlanName.Should().Be(SubscriptionPlanCatalog.PredefinedPlans["enterprise"].Name);
        // Enforcement decides what the user can use: it must resolve the same row.
        features.Should().BeEquivalentTo(SubscriptionPlanCatalog.GetPlanFeatures("enterprise"));
        features.Should().NotBeEquivalentTo(SubscriptionPlanCatalog.GetPlanFeatures("pro"), "precondition: the plans differ");
        limits.PlanId.Should().Be("enterprise");
        s.Sim.Handler.RequestsTo(HttpMethod.Get, "/v1/invoices/upcoming").Should().ContainSingle()
            .Which.Param("customer").Should().Be(s.StripeRow.StripeCustomerId);
        s.Sim.Handler.RequestsTo(HttpMethod.Post, "/v1/subscriptions/").Should().ContainSingle()
            .Which.Path.Should().Be($"/v1/subscriptions/{subId}");
    }

    // ------------------------------------------------------------------

    private static readonly byte[] PdfBytes = "%PDF-1.4 sim"u8.ToArray();

    private sealed record Scenario(
        StripeSimulator Sim,
        SailboatNexusContext Db,
        User User,
        SubscriptionStripeContext Context,
        SubscriptionCheckoutService Checkout,
        UserSubscription EndedGrant,
        UserSubscription StripeRow);

    /// <summary>Admin grants Pro through the real endpoint, then the user pays for Enterprise.</summary>
    private static async Task<Scenario> GrantThenCheckoutAsync()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);

        await Admin(db).UpdateUserPlan(user.AspNetUserId, new AdminSubscriptionsController.UpdateUserPlanRequest { PlanId = "pro" });

        var created = await checkout.CreateCheckoutSessionAsync(user.Id, "enterprise", SuccessUrl, CancelUrl);
        var payload = sim.CompleteCheckout(created.SessionId);
        var evt = EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret),
            StripeSimulator.WebhookSecret);
        await checkout.HandleCheckoutSessionCompletedAsync((Session)evt.Data.Object);

        var rows = await db.UserSubscriptions.AsNoTracking().Where(r => r.UserId == user.Id).OrderBy(r => r.Id).ToListAsync();
        rows.Should().HaveCount(2, "precondition: the ended grant and the paid Stripe row");
        rows[0].Source.Should().Be(SubscriptionSource.AdminGrant);
        rows[0].StripeCustomerId.Should().BeNull("S12: a complimentary grant carries no Stripe ids");
        rows[0].EndedAt.Should().NotBeNull();
        rows[1].Source.Should().Be(SubscriptionSource.Stripe);
        rows[1].StripeCustomerId.Should().StartWith("cus_sim_");
        return new Scenario(sim, db, user, context, checkout, rows[0], rows[1]);
    }

    private static AdminSubscriptionsController Admin(SailboatNexusContext db) => new(
        db, new Mock<ISubscriptionPlanService>().Object, new Mock<SailNexus.Managers.Abstract.Admin.IAdminAuditWriter>().Object,
        NullLogger<AdminSubscriptionsController>.Instance);

    private static BillingAndUsageService BillingService(Scenario s, ISubscriptionLifecycleService? lifecycle = null) => new(
        NullLogger<BillingAndUsageService>.Instance,
        new Mock<IStructuredLoggingService>().Object,
        s.Db,
        new Mock<IMetricsService>().Object,
        s.Context,
        lifecycle ?? new Mock<ISubscriptionLifecycleService>().Object,
        new Mock<ISubscriptionUsageTracker>().Object);

    /// <summary>The real lifecycle service over the scenario's database and simulated Stripe.</summary>
    private static SubscriptionLifecycleService Lifecycle(Scenario s) => new(
        NullLogger<SubscriptionLifecycleService>.Instance,
        new Mock<IStructuredLoggingService>().Object,
        s.Db,
        new Mock<ICacheService>().Object,
        new Mock<IMetricsService>().Object,
        s.Context);

    /// <summary>A live complimentary row as the grant endpoint wrote it (S12 shape: no Stripe ids).</summary>
    private static SubscriptionEnforcementService Enforcement(Scenario s) => new(
        s.Db, SailNexus.Tests.Unit.MockHelpers.CreateMockUserManager().Object,
        NullLogger<SubscriptionEnforcementService>.Instance, new Mock<ICacheService>().Object);

    private static UserSubscription LegacyGrant(User user, string planId, DateTime createdAt) => new()
    {
        AspNetUserId = user.AspNetUserId,
        UserId = user.Id,
        PlanId = planId,
        Status = SubscriptionStatus.Active,
        CurrentPeriodStart = createdAt,
        CurrentPeriodEnd = createdAt.AddMonths(1),
        CreatedAt = createdAt,
        UpdatedAt = createdAt,
        Source = SubscriptionSource.AdminGrant,
    };

    private static StripeWebhookHandler InvoiceHandler(Scenario s)
    {
        var factory = new Mock<IHttpClientFactory>();
        factory.Setup(f => f.CreateClient(It.IsAny<string>()))
            .Returns(() => new HttpClient(new PdfHandler()));
        return new StripeWebhookHandler(
            new Mock<IStructuredLoggingService>().Object,
            s.Db,
            new Mock<IMetricsService>().Object,
            factory.Object,
            s.Context);
    }

    private sealed class PdfHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(PdfBytes) });
    }
}
