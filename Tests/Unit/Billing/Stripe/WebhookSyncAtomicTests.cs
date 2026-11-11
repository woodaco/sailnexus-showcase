using System.Data.Common;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using SailNexus.Tests.Unit.Enrichment;
using Stripe;
using Xunit;

namespace SailNexus.Tests.Unit.Billing.StripeSimulation;

/// <summary>
/// S04 (FIND-106 / NEW-F6-15): webhook sync is complete and atomic.
/// <list type="bullet">
///   <item>The handler's writes and the <c>ProcessedStripeEvents</c> marker commit in one
///   transaction; the marker's key on the event id is the guard. A replay is a no-op (one
///   history row); a failed handler commits nothing, so its redelivery writes exactly once.</item>
///   <item><c>customer.subscription.updated</c> maps the new price to a catalog plan and syncs
///   <c>PlanId</c>; an unknown price leaves it unchanged, logged and counted.</item>
/// </list>
/// Runs the real checkout service and <see cref="StripeWebhookProcessor"/> against the Stripe
/// simulator over SQLite, so transactions and savepoints are real.
/// </summary>
public sealed class WebhookSyncAtomicTests : IDisposable
{
    private const string SuccessUrl = "https://app.test/checkout/success";
    private const string CancelUrl = "https://app.test/pricing";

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
    // subscription.updated syncs PlanId (the bar: a price change updates PlanId)
    // ------------------------------------------------------------------

    [Fact]
    public async Task SubscriptionUpdated_PriceChange_UpdatesPlanId_AndAReplayIsANoOp()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionPrice(s.SubscriptionId, s.Sim.CatalogPriceJson("enterprise"));
        var updated = Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId, "evt_s04_plan_change"));

        (await s.Processor.ProcessAsync(updated)).Should().Be(StripeWebhookOutcome.Processed);
        (await s.Processor.ProcessAsync(updated)).Should().Be(StripeWebhookOutcome.Duplicate, "Stripe redelivers any event whose ack timed out");

        var row = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
        row.PlanId.Should().Be("enterprise", "the plan follows the price (FIND-106)");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("enterprise"));
        row.AmountCents.Should().Be((long)(SubscriptionPlanCatalog.PredefinedPlans["enterprise"].Price * 100));
        row.Amount.Should().Be(SubscriptionPlanCatalog.PredefinedPlans["enterprise"].Price);

        var history = await s.Db.SubscriptionHistories.AsNoTracking()
            .Where(h => h.EventType == "subscription_updated").ToListAsync();
        history.Should().ContainSingle("the replay wrote nothing");
        history[0].Action.Should().Be("plan_changed");
        history[0].PreviousPlanId.Should().Be("pro");
        history[0].NewPlanId.Should().Be("enterprise");
        (await s.Db.ProcessedStripeEvents.AsNoTracking().CountAsync(e => e.EventId == "evt_s04_plan_change")).Should().Be(1);
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_plan_synced_from_webhook",
            It.Is<Dictionary<string, string>>(t => t["plan"] == "enterprise")), Times.Once);
    }

    [Fact]
    public async Task CheckoutCompleted_Replayed_RecordsOneRowAndOneHistoryEntry()
    {
        var s = await Arrange();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, "pro", SuccessUrl, CancelUrl);
        var completed = Verify(s.Sim.CompleteCheckout(created.SessionId, "evt_s04_checkout"));

        (await s.Processor.ProcessAsync(completed)).Should().Be(StripeWebhookOutcome.Processed);
        (await s.Processor.ProcessAsync(completed)).Should().Be(StripeWebhookOutcome.Duplicate);

        (await s.Db.UserSubscriptions.AsNoTracking().CountAsync(r => r.UserId == s.User.Id)).Should().Be(1);
        (await s.Db.SubscriptionHistories.AsNoTracking().CountAsync(h => h.EventType == "checkout_completed")).Should().Be(1);
    }

    [Fact]
    public async Task SubscriptionUpdated_SamePrice_StatusChange_KeepsPlan_AndRecordsTheStatusChange()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionStatus(s.SubscriptionId, SubscriptionStatus.PastDue);
        var before = s.Sim.Handler.Requests.Count;

        await s.Processor.ProcessAsync(Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId)));

        var row = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
        row.PlanId.Should().Be("pro");
        row.Status.Should().Be(SubscriptionStatus.PastDue);
        s.Sim.Handler.Requests.Skip(before).Should().NotContain(r => r.Path.StartsWith("/v1/prices", StringComparison.Ordinal)
                                                                 || r.Path.StartsWith("/v1/products", StringComparison.Ordinal),
            "the price the row already carries needs no lookup");
        (await s.Db.SubscriptionHistories.AsNoTracking().SingleAsync(h => h.EventType == "subscription_updated"))
            .Action.Should().Be("status_change");
    }

    [Fact]
    public async Task SubscriptionUpdated_DashboardPriceWithoutMetadata_ResolvesThePlanThroughItsProductAtStripe()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionPrice(s.SubscriptionId, s.Sim.CatalogPriceJson("enterprise", withMetadata: false));
        var before = s.Sim.Handler.Requests.Count;

        await s.Processor.ProcessAsync(Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId)));

        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId))
            .PlanId.Should().Be("enterprise");
        s.Sim.Handler.Requests.Skip(before).Should().Contain(r => r.Method == HttpMethod.Get && r.Path == "/v1/products/prod_sim_enterprise");
    }

    [Fact]
    public async Task SubscriptionUpdated_UnknownPrice_KeepsPlanIdAndPrice_AndIsReportedOnEveryEvent()
    {
        // The price fields stay on the plan's price: had the unknown price been recorded, the
        // next event on it would short-circuit to the old plan and go unreported.
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionPrice(s.SubscriptionId, s.Sim.AddUnlistedPrice("price_s04_unlisted"));

        (await s.Processor.ProcessAsync(Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId, "evt_s04_unknown_1"))))
            .Should().Be(StripeWebhookOutcome.Processed, "an unknown price is not a reason to make Stripe retry forever");
        (await s.Processor.ProcessAsync(Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId, "evt_s04_unknown_2"))))
            .Should().Be(StripeWebhookOutcome.Processed);

        var row = await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId);
        row.PlanId.Should().Be("pro", "an unknown price never guesses a plan");
        row.StripePriceId.Should().Be(StripeSimulator.PriceId("pro"), "the row's price always belongs to its plan");
        row.AmountCents.Should().Be((long)(SubscriptionPlanCatalog.PredefinedPlans["pro"].Price * 100));
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_update_unknown_price",
            It.Is<Dictionary<string, string>>(t => t["price"] == "price_s04_unlisted")), Times.Exactly(2),
            "the mismatch is reported until it is resolved, not only the first time");
        (await s.Db.SubscriptionHistories.AsNoTracking().AnyAsync(h => h.EventType == "subscription_updated")).Should().BeFalse();
    }

    // ------------------------------------------------------------------
    // Metrics count committed work only
    // ------------------------------------------------------------------

    [Fact]
    public async Task PlanSync_RolledBack_IsNotCounted_AndItsRedeliveryIsCountedOnce()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionPrice(s.SubscriptionId, s.Sim.CatalogPriceJson("enterprise"));
        var updated = Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId, "evt_s04_sync_rollback"));
        s.FailCacheInvalidation = true;

        var first = () => s.Processor.ProcessAsync(updated);
        await first.Should().ThrowAsync<InvalidOperationException>().WithMessage("*cache down*");
        s.Db.ChangeTracker.Clear();

        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId))
            .PlanId.Should().Be("pro", "the failed event rolled back");
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_plan_synced_from_webhook",
            It.IsAny<Dictionary<string, string>>()), Times.Never, "nothing was synced");

        s.FailCacheInvalidation = false;
        (await s.Processor.ProcessAsync(updated)).Should().Be(StripeWebhookOutcome.Processed);
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_plan_synced_from_webhook",
            It.Is<Dictionary<string, string>>(t => t["plan"] == "enterprise")), Times.Once);
    }

    [Fact]
    public async Task UnknownPrice_RolledBack_IsNotCounted_AndItsRedeliveryIsCountedOnce()
    {
        var s = await ArrangeSubscribedAsync("pro");
        s.Sim.SetSubscriptionPrice(s.SubscriptionId, s.Sim.AddUnlistedPrice("price_s04_unlisted_rb"));
        var updated = Verify(s.Sim.SubscriptionEvent("customer.subscription.updated", s.SubscriptionId, "evt_s04_unknown_rollback"));
        s.FailCacheInvalidation = true;

        var first = () => s.Processor.ProcessAsync(updated);
        await first.Should().ThrowAsync<InvalidOperationException>().WithMessage("*cache down*");
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_update_unknown_price",
            It.IsAny<Dictionary<string, string>>()), Times.Never);

        s.Db.ChangeTracker.Clear();
        s.FailCacheInvalidation = false;
        (await s.Processor.ProcessAsync(updated)).Should().Be(StripeWebhookOutcome.Processed);
        s.Metrics.Verify(m => m.IncrementCounterAsync("subscription_update_unknown_price",
            It.Is<Dictionary<string, string>>(t => t["price"] == "price_s04_unlisted_rb")), Times.Once);
    }

    [Fact]
    public async Task AfterCommit_RunsOnlyWhenTheWorkCommits()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var ran = new List<string>();
        Func<string, Func<Task>> record = name => () => { ran.Add(name); return Task.CompletedTask; };

        await AmbientTransaction.AfterCommitAsync(db.Database, record("no-transaction"));
        ran.Should().Equal("no-transaction");

        // Owned: queued, then run after the commit.
        await AmbientTransaction.RunAsync(db.Database, async _ =>
        {
            await AmbientTransaction.AfterCommitAsync(db.Database, record("owned"));
            ran.Should().Equal("no-transaction");
        });
        ran.Should().Equal("no-transaction", "owned");

        // Owned and thrown: dropped.
        var failing = () => AmbientTransaction.RunAsync(db.Database, async _ =>
        {
            await AmbientTransaction.AfterCommitAsync(db.Database, record("owned-thrown"));
            throw new InvalidOperationException("boom");
        });
        await failing.Should().ThrowAsync<InvalidOperationException>();

        // Joined: a nested rollback drops only the nested action; the rest wait for the owner.
        await using (var outer = await db.Database.BeginTransactionAsync())
        {
            await AmbientTransaction.AfterCommitAsync(db.Database, record("outer"));
            await AmbientTransaction.RunAsync(db.Database, async scope =>
            {
                await AmbientTransaction.AfterCommitAsync(db.Database, record("nested-rolled-back"));
                await scope.RollbackAsync();
            });
            await AmbientTransaction.RunAsync(db.Database, _ => AmbientTransaction.AfterCommitAsync(db.Database, record("nested-kept")));
            ran.Should().Equal("no-transaction", "owned");

            await outer.CommitAsync();
            await AmbientTransaction.RunAfterCommitAsync(AmbientTransaction.TakeAfterCommit(outer));
        }
        ran.Should().Equal("no-transaction", "owned", "outer", "nested-kept");

        // Joined and the owner rolls back: nothing runs.
        await using (var outer = await db.Database.BeginTransactionAsync())
        {
            await AmbientTransaction.RunAsync(db.Database, _ => AmbientTransaction.AfterCommitAsync(db.Database, record("outer-rolled-back")));
            await outer.RollbackAsync();
        }
        ran.Should().Equal("no-transaction", "owned", "outer", "nested-kept");
    }

    // ------------------------------------------------------------------
    // Atomicity: the handler's commit and the marker are one commit
    // ------------------------------------------------------------------

    [Fact]
    public async Task HandlerFailureAfterItsWrites_CommitsNothing_SoTheRedeliveryWritesExactlyOnce()
    {
        // Before S04 the handler committed its own transaction (past_due + history), the
        // failure after it answered 500 with no marker, and Stripe's redelivery wrote the
        // history a second time.
        var s = await ArrangeSubscribedAsync("pro");
        var failed = Verify(StripeWebhookSigner.BuildEvent("invoice.payment_failed", Invoice(s), "evt_s04_payment_failed"));
        s.FailCacheInvalidation = true;

        var first = () => s.Processor.ProcessAsync(failed);

        await first.Should().ThrowAsync<InvalidOperationException>().WithMessage("*cache down*");
        s.Db.ChangeTracker.Clear();
        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId))
            .Status.Should().Be(SubscriptionStatus.Active, "the handler's write rolled back with the failed event");
        (await s.Db.SubscriptionHistories.AsNoTracking().AnyAsync(h => h.EventType == "payment_failed")).Should().BeFalse();
        (await s.Db.ProcessedStripeEvents.AsNoTracking().AnyAsync(e => e.EventId == "evt_s04_payment_failed"))
            .Should().BeFalse("an unprocessed event must stay retryable");

        s.FailCacheInvalidation = false;
        (await s.Processor.ProcessAsync(failed)).Should().Be(StripeWebhookOutcome.Processed);
        (await s.Processor.ProcessAsync(failed)).Should().Be(StripeWebhookOutcome.Duplicate);

        (await s.Db.UserSubscriptions.AsNoTracking().SingleAsync(r => r.StripeSubscriptionId == s.SubscriptionId))
            .Status.Should().Be(SubscriptionStatus.PastDue);
        (await s.Db.SubscriptionHistories.AsNoTracking().CountAsync(h => h.EventType == "payment_failed"))
            .Should().Be(1, "one event, one history row");
    }

    [Fact]
    public async Task ConcurrentDelivery_CommittingTheMarkerFirst_IsAcknowledgedAsDuplicate_WithoutRunningTheHandler()
    {
        // Two deliveries of one event both pass the read-only check; the second commits its
        // marker first. The key on the event id refuses this one's insert — the old code's
        // AnyAsync check let both run the handler.
        var race = new CommitMarkerBeforeCheckInterceptor("evt_s04_race");
        var db = Track(EnrichmentTestFactory.NewSqliteDb(race));
        var checkout = new Mock<ISubscriptionCheckoutService>(MockBehavior.Strict);
        var processor = Processor(db, checkout.Object, new Mock<ICacheService>().Object, new Mock<IMetricsService>().Object);
        var stripeEvent = Verify(StripeWebhookSigner.BuildEvent("invoice.payment_failed",
            """{"id":"in_s04_race","object":"invoice","subscription":"sub_s04_race","metadata":{}}""", "evt_s04_race"));

        var outcome = await processor.ProcessAsync(stripeEvent);

        outcome.Should().Be(StripeWebhookOutcome.Duplicate);
        race.Fired.Should().BeTrue("the concurrent commit was simulated between the check and the insert");
        checkout.VerifyNoOtherCalls();
        (await db.ProcessedStripeEvents.AsNoTracking().CountAsync(e => e.EventId == "evt_s04_race")).Should().Be(1);
    }

    [Fact]
    public async Task UnknownEventType_IsMarkedProcessed()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var processor = Processor(db, new Mock<ISubscriptionCheckoutService>(MockBehavior.Strict).Object,
            new Mock<ICacheService>().Object, new Mock<IMetricsService>().Object);

        var outcome = await processor.ProcessAsync(Verify(StripeWebhookSigner.BuildEvent("customer.created",
            """{"id":"cus_s04","object":"customer","metadata":{}}""", "evt_s04_unknown")));

        outcome.Should().Be(StripeWebhookOutcome.Processed);
        (await db.ProcessedStripeEvents.AsNoTracking().AnyAsync(e => e.EventId == "evt_s04_unknown")).Should().BeTrue();
    }

    // ------------------------------------------------------------------
    // AmbientTransaction: handlers join the webhook's transaction
    // ------------------------------------------------------------------

    [Fact]
    public async Task AmbientTransaction_NestedRollback_UndoesOnlyTheNestedWork()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        await using (var outer = await db.Database.BeginTransactionAsync())
        {
            db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = "evt_outer", EventType = "t" });
            await db.SaveChangesAsync();

            await AmbientTransaction.RunAsync(db.Database, async scope =>
            {
                scope.IsOwned.Should().BeFalse("an open transaction is joined, not nested");
                db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = "evt_nested", EventType = "t" });
                await db.SaveChangesAsync();
                await scope.RollbackAsync();
            });

            await outer.CommitAsync();
        }

        var ids = await db.ProcessedStripeEvents.AsNoTracking().Select(e => e.EventId).ToListAsync();
        ids.Should().BeEquivalentTo(new[] { "evt_outer" });
    }

    [Fact]
    public async Task AmbientTransaction_NestedWork_IsUndoneByTheOuterRollback()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        await using (var outer = await db.Database.BeginTransactionAsync())
        {
            await AmbientTransaction.RunAsync(db.Database, async _ =>
            {
                db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = "evt_joined", EventType = "t" });
                await db.SaveChangesAsync();
            });

            await outer.RollbackAsync();
        }

        (await db.ProcessedStripeEvents.AsNoTracking().AnyAsync()).Should().BeFalse("the nested work never committed on its own");
    }

    [Fact]
    public async Task AmbientTransaction_Owned_RollsBackOnThrow_AndCommitsOtherwise()
    {
        var db = Track(EnrichmentTestFactory.NewSqliteDb());

        var failing = () => AmbientTransaction.RunAsync(db.Database, async scope =>
        {
            scope.IsOwned.Should().BeTrue();
            db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = "evt_thrown", EventType = "t" });
            await db.SaveChangesAsync();
            throw new InvalidOperationException("boom");
        });
        await failing.Should().ThrowAsync<InvalidOperationException>().WithMessage("boom");
        db.ChangeTracker.Clear();

        await AmbientTransaction.RunAsync(db.Database, async _ =>
        {
            db.ProcessedStripeEvents.Add(new ProcessedStripeEvent { EventId = "evt_kept", EventType = "t" });
            await db.SaveChangesAsync();
        });

        var ids = await db.ProcessedStripeEvents.AsNoTracking().Select(e => e.EventId).ToListAsync();
        ids.Should().BeEquivalentTo(new[] { "evt_kept" });
        db.Database.CurrentTransaction.Should().BeNull("an owned transaction is closed when the work ends");
    }

    // ------------------------------------------------------------------

    private sealed class Scenario
    {
        public required StripeSimulator Sim { get; init; }
        public required SailboatNexusContext Db { get; init; }
        public required User User { get; init; }
        public required SubscriptionCheckoutService Checkout { get; init; }
        public required StripeWebhookProcessor Processor { get; init; }
        public required Mock<IMetricsService> Metrics { get; init; }
        public string SubscriptionId { get; set; } = string.Empty;
        public bool FailCacheInvalidation { get; set; }
    }

    private async Task<Scenario> Arrange()
    {
        var sim = new StripeSimulator();
        var db = Track(EnrichmentTestFactory.NewSqliteDb());
        var user = await StripeSimulatorSmokeTests.SeedUserAsync(db);
        var metrics = new Mock<IMetricsService>();
        var cache = new Mock<ICacheService>();
        Scenario? scenario = null;
        cache.Setup(c => c.RemoveAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Returns(() => scenario!.FailCacheInvalidation
                ? Task.FromException(new InvalidOperationException("cache down"))
                : Task.CompletedTask);
        var context = new SubscriptionStripeContext(
            NullLogger<SubscriptionStripeContext>.Instance,
            new ConfigurationBuilder().Build(),
            sim.Settings,
            sim.Client,
            db,
            cache.Object);
        var checkout = new SubscriptionCheckoutService(
            NullLogger<SubscriptionCheckoutService>.Instance,
            new Mock<IStructuredLoggingService>().Object,
            db,
            cache.Object,
            metrics.Object,
            context,
            new Mock<ITransactionalEmailService>().Object);
        scenario = new Scenario
        {
            Sim = sim,
            Db = db,
            User = user,
            Checkout = checkout,
            Processor = Processor(db, checkout, cache.Object, metrics.Object),
            Metrics = metrics,
        };
        return scenario;
    }

    private async Task<Scenario> ArrangeSubscribedAsync(string planId)
    {
        var s = await Arrange();
        var created = await s.Checkout.CreateCheckoutSessionAsync(s.User.Id, planId, SuccessUrl, CancelUrl);
        var completed = Verify(s.Sim.CompleteCheckout(created.SessionId));
        (await s.Processor.ProcessAsync(completed)).Should().Be(StripeWebhookOutcome.Processed);
        s.SubscriptionId = ((Stripe.Checkout.Session)completed.Data.Object).SubscriptionId;
        return s;
    }

    private static StripeWebhookProcessor Processor(
        SailboatNexusContext db, ISubscriptionCheckoutService checkout, ICacheService cache, IMetricsService metrics) =>
        new(db, checkout, cache, metrics, NullLogger<StripeWebhookProcessor>.Instance);

    private SailboatNexusContext Track(SailboatNexusContext db)
    {
        _dbs.Add(db);
        return db;
    }

    private static string Invoice(Scenario s) => StripeFixtures.Render("invoice",
        ("id", "in_s04_failed"),
        ("amount_due", 2900L),
        ("amount_paid", 0L),
        ("attempt_count", 1),
        ("created", DateTimeOffset.UtcNow),
        ("customer", "cus_s04"),
        ("customer_email", s.User.Email),
        ("number", "S04-0001"),
        ("status", "open"),
        ("paid_at", null),
        ("subscription", s.SubscriptionId));

    private static Event Verify(string payload) =>
        EventUtility.ConstructEvent(payload, StripeWebhookSigner.Sign(payload, StripeSimulator.WebhookSecret),
            StripeSimulator.WebhookSecret);

    /// <summary>
    /// Plays the concurrent delivery: when the processor's read-only check for
    /// <c>eventId</c> runs, the other delivery commits the marker first and the check still
    /// answers "not processed" (it ran before that commit).
    /// </summary>
    private sealed class CommitMarkerBeforeCheckInterceptor : DbCommandInterceptor
    {
        private readonly string _eventId;

        public CommitMarkerBeforeCheckInterceptor(string eventId) => _eventId = eventId;

        public bool Fired { get; private set; }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (!Fired
                && command.CommandText.Contains("ProcessedStripeEvents", StringComparison.Ordinal)
                && command.CommandText.TrimStart().StartsWith("SELECT", StringComparison.OrdinalIgnoreCase)
                && command.Transaction == null)
            {
                Fired = true;
                using (var insert = command.Connection!.CreateCommand())
                {
                    insert.CommandText =
                        "INSERT INTO ProcessedStripeEvents (EventId, EventType, ProcessedAt) VALUES ($id, 'invoice.payment_failed', $at)";
                    var id = insert.CreateParameter();
                    id.ParameterName = "$id";
                    id.Value = _eventId;
                    insert.Parameters.Add(id);
                    var at = insert.CreateParameter();
                    at.ParameterName = "$at";
                    at.Value = DateTime.UtcNow.ToString("O");
                    insert.Parameters.Add(at);
                    insert.ExecuteNonQuery();
                }

                command.Parameters.Clear();
                command.CommandText = "SELECT 0";
            }

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }
    }
}
