using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;
using StripeSubscription = Stripe.Subscription;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S02 (FIND-095, FIND-096): <c>checkout.session.completed</c> resolves the right
/// <see cref="UserSubscription"/> row — by <c>StripeSubscriptionId</c>, then the
/// user's live <c>Source = Stripe</c> row, else a new Stripe row — and a live admin
/// grant is ENDED, never adopted. Runs the real checkout service against the
/// Stripe simulator with no network.
/// </summary>
public sealed class CheckoutCompletedRowResolutionTests
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

    [Fact]
    public async Task FirstCheckout_CreatesOneStripeRow_AndALinkedHistoryRow()
    {
        var (sim, db, user, checkout) = await ArrangeAsync();

        var session = await PayAsync(sim, checkout, user, "pro");
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var row = (await db.UserSubscriptions.ToListAsync()).Should().ContainSingle().Subject;
        row.Source.Should().Be(SubscriptionSource.Stripe);
        row.StripeSubscriptionId.Should().Be(session.SubscriptionId);
        row.PlanId.Should().Be("pro");
        row.AmountCents.Should().Be(2900, "the Stripe price's unit amount is recorded, not left at 0");
        row.EndedAt.Should().BeNull();
        var history = (await db.SubscriptionHistories.ToListAsync()).Should().ContainSingle().Subject;
        history.EventType.Should().Be("checkout_completed");
        history.UserSubscriptionId.Should().Be(row.Id, "the history row carries the real FK, not 0");
        history.SubscriptionId.Should().Be(row.Id);
        history.NewPlanId.Should().Be("pro");
    }

    [Fact]
    public async Task RedeliveredCompletion_ResolvesTheSameRowByStripeSubscriptionId()
    {
        var (sim, db, user, checkout) = await ArrangeAsync();
        var session = await PayAsync(sim, checkout, user, "pro");

        await checkout.HandleCheckoutSessionCompletedAsync(session);
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var row = (await db.UserSubscriptions.ToListAsync()).Should().ContainSingle().Subject;
        row.StripeSubscriptionId.Should().Be(session.SubscriptionId);
    }

    [Fact]
    public async Task AdminGrantThenRealCheckout_EndsTheGrant_AndLaterStripeEventsReachTheStripeRow()
    {
        var (sim, db, user, checkout) = await ArrangeAsync();
        var grant = AdminGrant(user, "pro");
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        var session = await PayAsync(sim, checkout, user, "enterprise");
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        // Two rows: the grant is ended (not overwritten), the paid subscription is its own Stripe row.
        var rows = await db.UserSubscriptions.AsNoTracking().OrderBy(s => s.Id).ToListAsync();
        rows.Should().HaveCount(2);
        var endedGrant = rows[0];
        endedGrant.Id.Should().Be(grant.Id);
        endedGrant.Source.Should().Be(SubscriptionSource.AdminGrant, "provenance is never rewritten");
        endedGrant.PlanId.Should().Be("pro");
        endedGrant.StripeSubscriptionId.Should().BeNull("a grant never borrows the paid subscription's ids");
        endedGrant.Status.Should().Be(SubscriptionStatus.Canceled);
        endedGrant.EndedAt.Should().NotBeNull();
        endedGrant.CanceledAt.Should().NotBeNull();
        var stripeRow = rows[1];
        stripeRow.Source.Should().Be(SubscriptionSource.Stripe);
        stripeRow.StripeSubscriptionId.Should().Be(session.SubscriptionId);
        stripeRow.PlanId.Should().Be("enterprise");

        var histories = await db.SubscriptionHistories.AsNoTracking().ToListAsync();
        histories.Should().ContainSingle(h => h.EventType == "admin_grant_superseded")
            .Which.Should().Match<SubscriptionHistory>(h =>
                h.UserSubscriptionId == grant.Id
                && h.PreviousStatus == SubscriptionStatus.Active
                && h.NewStatus == SubscriptionStatus.Canceled);
        histories.Should().ContainSingle(h => h.EventType == "checkout_completed")
            .Which.UserSubscriptionId.Should().Be(stripeRow.Id);

        // The one entitled row is the Stripe one.
        var entitled = await db.UserSubscriptions.Where(s => s.UserId == user.Id).ActiveSubscriptions().ToListAsync();
        entitled.Should().ContainSingle().Which.Id.Should().Be(stripeRow.Id);

        // FIND-096: later Stripe events for the paid subscription are applied, not skipped.
        var updated = ParseSubscription(sim.SubscriptionEvent("customer.subscription.updated", session.SubscriptionId));
        updated.CancelAtPeriodEnd = true;
        await checkout.HandleSubscriptionUpdatedAsync(updated);
        (await Reload(db, stripeRow.Id)).CancelAtPeriodEnd.Should().BeTrue();

        await checkout.HandlePaymentFailedAsync(new Invoice
        {
            Id = "in_s02_failed",
            SubscriptionId = session.SubscriptionId,
            AmountDue = 9900,
            Currency = "usd",
            Status = "open",
        });
        (await Reload(db, stripeRow.Id)).Status.Should().Be(SubscriptionStatus.PastDue);

        var deleted = ParseSubscription(sim.SubscriptionEvent("customer.subscription.deleted", session.SubscriptionId));
        await checkout.HandleSubscriptionDeletedAsync(deleted);
        var canceled = await Reload(db, stripeRow.Id);
        canceled.Status.Should().Be(SubscriptionStatus.Canceled);
        canceled.EndedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task AdminGrantWithACollidingSyntheticId_IsNeverAdoptedByTheCheckout()
    {
        var (sim, db, user, checkout) = await ArrangeAsync();
        var session = await PayAsync(sim, checkout, user, "pro");
        var grant = AdminGrant(user, "basic");
        grant.StripeSubscriptionId = session.SubscriptionId; // worst case: the id lookup matches the grant
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var rows = await db.UserSubscriptions.AsNoTracking().ToListAsync();
        rows.Should().HaveCount(2);
        rows.Single(r => r.Id == grant.Id).Should().Match<UserSubscription>(r =>
            r.Source == SubscriptionSource.AdminGrant && r.PlanId == "basic" && r.EndedAt != null);
        rows.Single(r => r.Id != grant.Id).Should().Match<UserSubscription>(r =>
            r.Source == SubscriptionSource.Stripe && r.PlanId == "pro" && r.EndedAt == null);
    }

    [Fact]
    public async Task UserWithALiveRowStripeNoLongerKnows_ClosesTheStaleRow_AndRecordsTheNewSubscription()
    {
        // S03 replaced the S02 rebind: a live-looking row whose subscription Stripe no longer
        // has (a missed customer.subscription.deleted) is closed with history, and the paid
        // checkout gets its own row. Nothing is cancelled at Stripe.
        var (sim, db, user, checkout) = await ArrangeAsync();
        var existing = StripeRow(user, "sub_s02_previous", "basic", SubscriptionStatus.PastDue);
        db.UserSubscriptions.Add(existing);
        await db.SaveChangesAsync();

        var session = await PayAsync(sim, checkout, user, "pro");
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var rows = await db.UserSubscriptions.AsNoTracking().OrderBy(r => r.Id).ToListAsync();
        rows.Should().HaveCount(2);
        rows[0].Id.Should().Be(existing.Id);
        rows[0].StripeSubscriptionId.Should().Be("sub_s02_previous", "the stale row keeps its own id — never rebound");
        rows[0].Status.Should().Be(SubscriptionStatus.Canceled);
        rows[0].EndedAt.Should().NotBeNull();
        rows[1].StripeSubscriptionId.Should().Be(session.SubscriptionId);
        rows[1].PlanId.Should().Be("pro");
        rows[1].EndedAt.Should().BeNull();
        var histories = await db.SubscriptionHistories.AsNoTracking().ToListAsync();
        histories.Should().ContainSingle(h => h.EventType == "stale_subscription_closed")
            .Which.Should().Match<SubscriptionHistory>(h =>
                h.UserSubscriptionId == existing.Id && h.PreviousStatus == SubscriptionStatus.PastDue);
        histories.Should().ContainSingle(h => h.EventType == "checkout_completed")
            .Which.UserSubscriptionId.Should().Be(rows[1].Id);
        sim.Handler.RequestsTo(HttpMethod.Delete, "/v1/subscriptions/").Should().BeEmpty();
    }

    [Theory]
    [InlineData(SubscriptionStatus.Canceled)]
    [InlineData(SubscriptionStatus.IncompleteExpired)]
    [InlineData(SubscriptionStatus.Active)] // a live status, but EndedAt is set
    public async Task EndedStripeRows_AreHistory_AndANewRowIsCreated(string status)
    {
        var (sim, db, user, checkout) = await ArrangeAsync();
        var old = StripeRow(user, "sub_s02_old", "basic", status);
        old.EndedAt = DateTime.UtcNow.AddDays(-2);
        db.UserSubscriptions.Add(old);
        await db.SaveChangesAsync();

        var session = await PayAsync(sim, checkout, user, "pro");
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var rows = await db.UserSubscriptions.AsNoTracking().ToListAsync();
        rows.Should().HaveCount(2);
        rows.Single(r => r.Id == old.Id).Should().Match<UserSubscription>(r =>
            r.StripeSubscriptionId == "sub_s02_old" && r.PlanId == "basic" && r.Status == status);
        rows.Single(r => r.Id != old.Id).StripeSubscriptionId.Should().Be(session.SubscriptionId);
    }

    [Fact]
    public async Task AnotherUsersLiveRows_AreUntouched()
    {
        var (sim, db, user, checkout) = await ArrangeAsync();
        var other = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        db.UserSubscriptions.AddRange(
            StripeRow(other, "sub_s02_other", "basic", SubscriptionStatus.Active),
            AdminGrant(other, "pro"));
        await db.SaveChangesAsync();

        var session = await PayAsync(sim, checkout, user, "pro");
        await checkout.HandleCheckoutSessionCompletedAsync(session);

        var others = await db.UserSubscriptions.AsNoTracking().Where(s => s.UserId == other.Id).ToListAsync();
        others.Should().HaveCount(2).And.OnlyContain(s => s.EndedAt == null && s.Status == SubscriptionStatus.Active);
        (await db.UserSubscriptions.CountAsync(s => s.UserId == user.Id)).Should().Be(1);
    }

    // ------------------------------------------------------------------

    private static async Task<(StripeSimulator Sim, SailboatNexusContext Db, User User, SubscriptionCheckoutService Checkout)> ArrangeAsync()
    {
        var sim = new StripeSimulator();
        var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (_, checkout) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        return (sim, db, user, checkout);
    }

    private static async Task<Session> PayAsync(StripeSimulator sim, SubscriptionCheckoutService checkout, User user, string planId)
    {
        var created = await checkout.CreateCheckoutSessionAsync(user.Id, planId, SuccessUrl, CancelUrl);
        var payload = sim.CompleteCheckout(created.SessionId);
        var evt = EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret),
            StripeSimulator.WebhookSecret);
        return (Session)evt.Data.Object;
    }

    private static StripeSubscription ParseSubscription(string eventJson) =>
        (StripeSubscription)EventUtility.ParseEvent(eventJson).Data.Object;

    private static async Task<UserSubscription> Reload(SailboatNexusContext db, int id)
    {
        var row = await db.UserSubscriptions.SingleAsync(s => s.Id == id);
        await db.Entry(row).ReloadAsync();
        return row;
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
