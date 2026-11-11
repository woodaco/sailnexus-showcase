using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Infrastructure;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S02 (FIND-096): direct unit tests for the grant-supersession logic and the
/// NewestFirst ordering invariant. The full checkout/webhook flow is exercised by
/// <see cref="GrantThenCheckoutReadersTests"/>; these isolate the two recently
/// changed pieces — AdminGrantSupersession (a paid Stripe row supersedes live
/// admin grants on the renewal path) and UserSubscriptionQueries.NewestFirst
/// (every "the user's current row" pick breaks CreatedAt ties by Id) — and the
/// IsEntitled predicate they both rely on.
/// </summary>
public sealed class AdminGrantSupersessionTests
{
    // ------------------------------------------------------------------
    // AdminGrantSupersession.EndLiveGrantsAsync
    // ------------------------------------------------------------------

    [Fact]
    public async Task EndLiveGrantsAsync_EndsAllLiveGrants()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var grant1 = LiveGrant(user, "pro", now.AddMonths(-2));
        var grant2 = LiveGrant(user, "enterprise", now.AddMonths(-1));
        db.UserSubscriptions.Add(grant1);
        db.UserSubscriptions.Add(grant2);
        await db.SaveChangesAsync();

        var count = await AdminGrantSupersession.EndLiveGrantsAsync(
            db, user.Id, user.AspNetUserId, "pro",
            "test supersession", new { test = true }, now);
        await db.SaveChangesAsync();

        count.Should().Be(2);
        var ended1 = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant1.Id);
        var ended2 = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant2.Id);
        ended1.Status.Should().Be(SubscriptionStatus.Canceled);
        ended1.EndedAt.Should().NotBeNull();
        ended1.CancelAtPeriodEnd.Should().BeFalse();
        ended2.Status.Should().Be(SubscriptionStatus.Canceled);
        ended2.EndedAt.Should().NotBeNull();
    }

    [Fact]
    public async Task EndLiveGrantsAsync_SkipsEndedGrants()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var liveGrant = LiveGrant(user, "pro", now.AddMonths(-2));
        var endedGrant = LiveGrant(user, "basic", now.AddMonths(-4));
        endedGrant.Status = SubscriptionStatus.Canceled;
        endedGrant.EndedAt = now.AddMonths(-1);
        db.UserSubscriptions.Add(liveGrant);
        db.UserSubscriptions.Add(endedGrant);
        await db.SaveChangesAsync();

        var count = await AdminGrantSupersession.EndLiveGrantsAsync(
            db, user.Id, user.AspNetUserId, "pro",
            "test supersession", new { test = true }, now);
        await db.SaveChangesAsync();

        count.Should().Be(1);
        var ended = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == endedGrant.Id);
        ended.EndedAt.Should().Be(now.AddMonths(-1), "an already-ended grant is left untouched");
    }

    [Fact]
    public async Task EndLiveGrantsAsync_WritesASupersededHistoryEntryPerGrant()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var grant = LiveGrant(user, "pro", now.AddMonths(-2));
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        await AdminGrantSupersession.EndLiveGrantsAsync(
            db, user.Id, user.AspNetUserId, "enterprise",
            "the paid Stripe subscription sub_test (customer.subscription.updated)",
            new { stripe_subscription_id = "sub_test" }, now);
        await db.SaveChangesAsync();

        var history = await db.SubscriptionHistories.AsNoTracking()
            .SingleAsync(h => h.SubscriptionId == grant.Id);
        history.EventType.Should().Be(AdminGrantSupersession.HistoryEventType);
        history.Action.Should().Be("ended");
        history.PreviousStatus.Should().Be(SubscriptionStatus.Active);
        history.NewStatus.Should().Be(SubscriptionStatus.Canceled);
        history.PreviousPlanId.Should().Be("pro");
        history.NewPlanId.Should().Be("enterprise");
        history.Description.Should().Contain("superseded by");
    }

    // ------------------------------------------------------------------
    // AdminGrantSupersession.EndLiveGrantsIfEntitledAsync (the renewal path)
    // ------------------------------------------------------------------

    [Fact]
    public async Task EndLiveGrantsIfEntitledAsync_WhenStripeRowEntitled_EndsGrants()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        db.UserSubscriptions.Add(StripeRow(user, "pro", now.AddMonths(-1), now.AddMonths(1), "sub_paid"));
        db.UserSubscriptions.Add(LiveGrant(user, "basic", now.AddMonths(-3)));
        await db.SaveChangesAsync();

        var paidRow = await db.UserSubscriptions.SingleAsync(r => r.StripeSubscriptionId == "sub_paid");
        var count = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(
            db, paidRow, "customer.subscription.updated",
            new { stripe_subscription_id = "sub_paid" }, now);
        await db.SaveChangesAsync();

        count.Should().Be(1);
        var ended = await db.UserSubscriptions.AsNoTracking()
            .SingleAsync(r => r.UserId == user.Id && r.Source == SubscriptionSource.AdminGrant);
        ended.Status.Should().Be(SubscriptionStatus.Canceled);
    }

    [Fact]
    public async Task EndLiveGrantsIfEntitledAsync_WhenStripeRowUnpaid_LeavesGrantAlone()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var unpaidRow = StripeRow(user, "pro", now.AddMonths(-2), now.AddMonths(-1), "sub_unpaid");
        unpaidRow.Status = SubscriptionStatus.Unpaid;
        var grant = LiveGrant(user, "basic", now.AddMonths(-4));
        db.UserSubscriptions.Add(unpaidRow);
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        var count = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(
            db, unpaidRow, "customer.subscription.updated",
            new { stripe_subscription_id = "sub_unpaid" }, now);
        await db.SaveChangesAsync();

        count.Should().Be(0, "an unpaid Stripe row entitles nobody, so the grant stays");
        var grantRow = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id);
        grantRow.Status.Should().Be(SubscriptionStatus.Active);
        grantRow.EndedAt.Should().BeNull();
    }

    [Fact]
    public async Task EndLiveGrantsIfEntitledAsync_WhenStripeRowPastDueWithinGrace_EndsGrant()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var pastDue = StripeRow(user, "pro", now.AddMonths(-2), now.AddMonths(-1), "sub_past_due");
        pastDue.Status = SubscriptionStatus.PastDue;
        pastDue.PastDueGraceEndsAt = now.AddHours(24);
        var grant = LiveGrant(user, "basic", now.AddMonths(-4));
        db.UserSubscriptions.Add(pastDue);
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        var count = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(
            db, pastDue, "customer.subscription.updated",
            new { stripe_subscription_id = "sub_past_due" }, now);
        await db.SaveChangesAsync();

        count.Should().Be(1, "a past_due row inside its grace window still entitles the user");
        var ended = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id);
        ended.Status.Should().Be(SubscriptionStatus.Canceled);
    }

    [Fact]
    public async Task EndLiveGrantsIfEntitledAsync_WhenStripeRowPastDueBeyondGrace_LeavesGrantAlone()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var pastDue = StripeRow(user, "pro", now.AddMonths(-2), now.AddMonths(-1), "sub_past_due_expired");
        pastDue.Status = SubscriptionStatus.PastDue;
        pastDue.PastDueGraceEndsAt = now.AddHours(-24);
        var grant = LiveGrant(user, "basic", now.AddMonths(-4));
        db.UserSubscriptions.Add(pastDue);
        db.UserSubscriptions.Add(grant);
        await db.SaveChangesAsync();

        var count = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(
            db, pastDue, "customer.subscription.updated",
            new { stripe_subscription_id = "sub_past_due_expired" }, now);
        await db.SaveChangesAsync();

        count.Should().Be(0, "a past_due row past its grace window entitles nobody");
        var grantRow = await db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.Id == grant.Id);
        grantRow.Status.Should().Be(SubscriptionStatus.Active);
    }

    // ------------------------------------------------------------------
    // NewestFirst tie-break
    // ------------------------------------------------------------------

    [Fact]
    public async Task NewestFirst_WhenTwoEntitledRowsShareCreatedAt_PicksTheHigherId()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var now = DateTime.UtcNow;

        var lowerId = LiveGrant(user, "basic", now);
        var higherId = StripeRow(user, "pro", now.AddMonths(-1), now.AddMonths(1), "sub_tie");
        higherId.CreatedAt = now; // force the CreatedAt tie
        db.UserSubscriptions.Add(lowerId);
        db.UserSubscriptions.Add(higherId);
        await db.SaveChangesAsync();

        var result = await db.UserSubscriptions
            .Where(s => s.UserId == user.Id)
            .ActiveSubscriptions()
            .NewestFirst()
            .FirstOrDefaultAsync();

        result!.Id.Should().Be(higherId.Id, "a CreatedAt tie is broken by Id descending");
        result.Source.Should().Be(SubscriptionSource.Stripe);
    }

    [Fact]
    public async Task NewestFirst_NewerCreatedAtWinsOverAnOlderHigherIdRow()
    {
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var older = DateTime.UtcNow.AddHours(-1);
        var newer = DateTime.UtcNow;

        db.UserSubscriptions.Add(StripeRow(user, "pro", older.AddMonths(-1), older.AddMonths(1), "sub_older"));
        var newerGrant = LiveGrant(user, "basic", newer);
        newerGrant.CurrentPeriodEnd = newer.AddMonths(1);
        db.UserSubscriptions.Add(newerGrant);
        await db.SaveChangesAsync();

        var result = await db.UserSubscriptions
            .Where(s => s.UserId == user.Id)
            .ActiveSubscriptions()
            .NewestFirst()
            .FirstOrDefaultAsync();

        result!.Id.Should().Be(newerGrant.Id, "CreatedAt orders first: the newer row wins regardless of Id");
        result.Source.Should().Be(SubscriptionSource.AdminGrant);
    }

    // ------------------------------------------------------------------
    // SubscriptionLifecycleService: the named method breaks the tie the same way
    // ------------------------------------------------------------------

    [Fact]
    public async Task GetUserSubscriptionAsync_WhenTwoEntitledRowsShareCreatedAt_PicksTheHigherId()
    {
        var sim = new StripeSimulator();
        await using var db = StripeSimulatorSmokeTests.CreateDb();
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var (context, _) = StripeSimulatorSmokeTests.CreateStack(sim, db);
        var now = DateTime.UtcNow;

        var grant = LiveGrant(user, "basic", now);
        var stripeRow = StripeRow(user, "pro", now.AddMonths(-1), now.AddMonths(1), "sub_tie_get");
        stripeRow.CreatedAt = now; // tie the CreatedAt
        db.UserSubscriptions.Add(grant);
        db.UserSubscriptions.Add(stripeRow);
        await db.SaveChangesAsync();

        var lifecycle = new SubscriptionLifecycleService(
            NullLogger<SubscriptionLifecycleService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            new Mock<ICacheService>().Object,
            new Mock<IMetricsService>().Object,
            context);

        var result = await lifecycle.GetUserSubscriptionAsync(user.Id);

        result!.Id.Should().Be(stripeRow.StripeSubscriptionId,
            "GetUserSubscriptionAsync breaks the CreatedAt tie by Id (the Stripe row wins)");
        result.Source.Should().Be(SubscriptionSource.Stripe);
    }

    // ------------------------------------------------------------------
    // UserSubscriptionQueries.IsEntitled — the predicate the renewal path keys on
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(SubscriptionStatus.Active, "2026-10-02T00:00:00Z", null, "2026-10-01T00:00:00Z", true)]
    [InlineData(SubscriptionStatus.Active, "2026-09-30T00:00:00Z", null, "2026-10-01T00:00:00Z", false)]
    [InlineData(SubscriptionStatus.Trialing, "2026-10-02T00:00:00Z", null, "2026-10-01T00:00:00Z", true)]
    [InlineData(SubscriptionStatus.Trialing, "2026-09-30T00:00:00Z", null, "2026-10-01T00:00:00Z", false)]
    [InlineData(SubscriptionStatus.PastDue, "2026-09-30T00:00:00Z", "2026-10-02T00:00:00Z", "2026-10-01T00:00:00Z", true)]
    [InlineData(SubscriptionStatus.PastDue, "2026-09-30T00:00:00Z", "2026-10-01T00:00:00Z", "2026-10-01T00:00:00Z", false)]
    [InlineData(SubscriptionStatus.PastDue, "2026-09-30T00:00:00Z", null, "2026-10-01T00:00:00Z", false)]
    [InlineData(SubscriptionStatus.Unpaid, "2026-09-30T00:00:00Z", null, "2026-10-01T00:00:00Z", false)]
    [InlineData(SubscriptionStatus.Canceled, "2026-10-02T00:00:00Z", null, "2026-10-01T00:00:00Z", false)]
    public void IsEntitled_MatchesTheStatusPeriodAndGraceRule(
        string status, string periodEnd, string? graceEnd, string now, bool expected)
    {
        var entitled = UserSubscriptionQueries.IsEntitled(
            status,
            DateTime.Parse(periodEnd, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal),
            graceEnd != null ? DateTime.Parse(graceEnd, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal) : null,
            DateTime.Parse(now, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal));

        entitled.Should().Be(expected);
    }

    // ------------------------------------------------------------------
    // Row factories
    // ------------------------------------------------------------------

    /// <summary>A live admin_grant row (S12 shape: no Stripe ids) created at <paramref name="createdAt"/>.</summary>
    private static UserSubscription LiveGrant(User user, string planId, DateTime createdAt) => new()
    {
        UserId = user.Id,
        AspNetUserId = user.AspNetUserId,
        PlanId = planId,
        Status = SubscriptionStatus.Active,
        CurrentPeriodStart = createdAt,
        CurrentPeriodEnd = createdAt.AddMonths(1),
        CreatedAt = createdAt,
        UpdatedAt = createdAt,
        Source = SubscriptionSource.AdminGrant,
    };

    /// <summary>A Stripe-backed row with the given period.</summary>
    private static UserSubscription StripeRow(User user, string planId, DateTime periodStart, DateTime periodEnd, string stripeSubscriptionId) => new()
    {
        UserId = user.Id,
        AspNetUserId = user.AspNetUserId,
        PlanId = planId,
        Status = SubscriptionStatus.Active,
        CurrentPeriodStart = periodStart,
        CurrentPeriodEnd = periodEnd,
        CreatedAt = periodStart,
        UpdatedAt = periodEnd,
        Source = SubscriptionSource.Stripe,
        StripeSubscriptionId = stripeSubscriptionId,
    };
}
