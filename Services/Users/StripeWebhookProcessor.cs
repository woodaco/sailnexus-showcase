using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Enums;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using Stripe;
using Stripe.Checkout;

namespace SailNexus.Services.Users;

/// <summary>What happened to one signature-verified Stripe event.</summary>
public enum StripeWebhookOutcome
{
    /// <summary>Dispatched and committed together with its <c>ProcessedStripeEvents</c> marker.</summary>
    Processed,

    /// <summary>The event id was already committed: a replay, acknowledged without any work.</summary>
    Duplicate,
}

/// <summary>
/// S04 (FIND-106): runs one verified Stripe event exactly once. See <see cref="StripeWebhookProcessor"/>.
/// </summary>
public interface IStripeWebhookProcessor
{
    /// <summary>
    /// Dispatches <paramref name="stripeEvent"/> to its handler. Throws when the handler fails;
    /// nothing is then committed (not even the marker), so Stripe's redelivery retries it.
    /// </summary>
    Task<StripeWebhookOutcome> ProcessAsync(Event stripeEvent, CancellationToken cancellationToken = default);
}

/// <summary>
/// S04 (FIND-106 / NEW-F6-15): webhook sync is atomic. The handler's writes and the
/// <see cref="ProcessedStripeEvent"/> marker commit in ONE transaction, and the marker's primary
/// key on the event id is the guard:
/// <list type="number">
///   <item>the marker is inserted first, so a concurrent delivery of the same event blocks on
///   the key and then fails it (and is acknowledged as a duplicate) instead of racing past a
///   read-only check;</item>
///   <item>the handler runs inside the same transaction — its own "transaction" joins this one
///   (<see cref="AmbientTransaction"/>);</item>
///   <item>a handler failure rolls back the marker with the work, so the redelivery retries it; a
///   commit failure can no longer leave the work committed and the marker missing (the old
///   separate commits did, and the redelivery then wrote the history a second time).</item>
/// </list>
/// Subscription caches are invalidated, and the handlers' success metrics
/// (<see cref="AmbientTransaction.AfterCommitAsync"/>) recorded, only after the commit, so no
/// reader can re-cache the pre-commit row and a rolled-back or retried event is never counted. On a non-relational provider (the in-memory test provider) there is no
/// transaction: the marker is written after a successful dispatch.
/// </summary>
public sealed class StripeWebhookProcessor : IStripeWebhookProcessor
{
    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionCheckoutService _checkoutService;
    private readonly ICacheService _cacheService;
    private readonly IMetricsService _metricsService;
    private readonly ILogger<StripeWebhookProcessor> _logger;

    public StripeWebhookProcessor(
        SailboatNexusContext context,
        ISubscriptionCheckoutService checkoutService,
        ICacheService cacheService,
        IMetricsService metricsService,
        ILogger<StripeWebhookProcessor> logger)
    {
        _context = context;
        _checkoutService = checkoutService;
        _cacheService = cacheService;
        _metricsService = metricsService;
        _logger = logger;
    }

    public async Task<StripeWebhookOutcome> ProcessAsync(Event stripeEvent, CancellationToken cancellationToken = default)
    {
        // Fast path for the common sequential replay; the key below is the real guard.
        if (await IsMarkedAsync(stripeEvent.Id, cancellationToken))
        {
            return await DuplicateAsync(stripeEvent);
        }

        var outcome = _context.Database.IsRelational()
            ? await ProcessAtomicallyAsync(stripeEvent, cancellationToken)
            : await ProcessWithoutTransactionAsync(stripeEvent, cancellationToken);

        if (outcome == StripeWebhookOutcome.Duplicate)
        {
            return await DuplicateAsync(stripeEvent);
        }

        await InvalidateTouchedSubscriptionCachesAsync(cancellationToken);
        await _metricsService.IncrementCounterAsync("stripe_webhook_events_processed",
            new Dictionary<string, string> { ["type"] = stripeEvent.Type });
        return StripeWebhookOutcome.Processed;
    }

    private async Task<StripeWebhookOutcome> ProcessAtomicallyAsync(Event stripeEvent, CancellationToken cancellationToken)
    {
        var strategy = _context.Database.CreateExecutionStrategy();
        var attempt = 0;
        IReadOnlyList<Func<Task>> afterCommit = Array.Empty<Func<Task>>();
        var outcome = await strategy.ExecuteAsync(async () =>
        {
            if (attempt++ > 0)
            {
                // A transient-failure retry starts from the database, not from the entities
                // the failed attempt loaded and modified.
                _context.ChangeTracker.Clear();
            }

            await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
            _context.ProcessedStripeEvents.Add(Marker(stripeEvent));
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // The insert failed. It is a duplicate only if the event id is now committed
                // by the concurrent delivery that held the key; any other failure propagates
                // (500, and Stripe retries).
                await transaction.RollbackAsync(cancellationToken);
                _context.ChangeTracker.Clear();
                if (await IsMarkedAsync(stripeEvent.Id, cancellationToken))
                {
                    return StripeWebhookOutcome.Duplicate;
                }
                throw;
            }

            await DispatchAsync(stripeEvent);
            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            // The handlers' success counters were queued against this transaction; a rolled
            // back or retried attempt's queue is dropped with it.
            afterCommit = AmbientTransaction.TakeAfterCommit(transaction);
            return StripeWebhookOutcome.Processed;
        });

        await AmbientTransaction.RunAfterCommitAsync(afterCommit);
        return outcome;
    }

    private async Task<StripeWebhookOutcome> ProcessWithoutTransactionAsync(Event stripeEvent, CancellationToken cancellationToken)
    {
        await DispatchAsync(stripeEvent);
        _context.ProcessedStripeEvents.Add(Marker(stripeEvent));
        await _context.SaveChangesAsync(cancellationToken);
        return StripeWebhookOutcome.Processed;
    }

    private async Task DispatchAsync(Event stripeEvent)
    {
        switch (stripeEvent.Type)
        {
            case StripeEventTypes.CheckoutSessionCompleted:
                if (stripeEvent.Data.Object is Session session)
                    await _checkoutService.HandleCheckoutSessionCompletedAsync(session);
                break;

            case StripeEventTypes.CustomerSubscriptionCreated:
                if (stripeEvent.Data.Object is Stripe.Subscription createdSub)
                    await _checkoutService.HandleSubscriptionCreatedAsync(createdSub);
                break;

            case StripeEventTypes.CustomerSubscriptionUpdated:
                if (stripeEvent.Data.Object is Stripe.Subscription updatedSub)
                    await _checkoutService.HandleSubscriptionUpdatedAsync(updatedSub);
                break;

            case StripeEventTypes.CustomerSubscriptionDeleted:
                if (stripeEvent.Data.Object is Stripe.Subscription deletedSub)
                    await _checkoutService.HandleSubscriptionDeletedAsync(deletedSub);
                break;

            case StripeEventTypes.InvoicePaymentSucceeded:
                if (stripeEvent.Data.Object is Invoice paidInvoice)
                    await _checkoutService.HandlePaymentSucceededAsync(paidInvoice);
                break;

            case StripeEventTypes.InvoicePaymentFailed:
                if (stripeEvent.Data.Object is Invoice failedInvoice)
                    await _checkoutService.HandlePaymentFailedAsync(failedInvoice);
                break;

            case StripeEventTypes.CustomerSubscriptionTrialWillEnd:
                if (stripeEvent.Data.Object is Stripe.Subscription trialSub)
                    await _checkoutService.HandleTrialWillEndAsync(trialSub);
                break;

            case StripeEventTypes.SubscriptionScheduleReleased:
            case StripeEventTypes.SubscriptionScheduleCanceled:
                if (stripeEvent.Data.Object is SubscriptionSchedule endedSchedule)
                    await _checkoutService.HandleSubscriptionScheduleEndedAsync(endedSchedule);
                break;

            case StripeEventTypes.CustomerDeleted:
                if (stripeEvent.Data.Object is Customer deletedCustomer)
                    await _checkoutService.HandleCustomerDeletedAsync(deletedCustomer);
                break;

            default:
                _logger.LogInformation("Unhandled Stripe event type: {EventType}", stripeEvent.Type);
                break;
        }
    }

    private async Task InvalidateTouchedSubscriptionCachesAsync(CancellationToken cancellationToken)
    {
        var userIds = _context.ChangeTracker.Entries<UserSubscription>()
            .Select(e => e.Entity.UserId)
            .Distinct()
            .ToList();
        foreach (var userId in userIds)
        {
            await _cacheService.RemoveAsync($"user_subscription:{userId}", cancellationToken);
        }
    }

    private async Task<StripeWebhookOutcome> DuplicateAsync(Event stripeEvent)
    {
        _logger.LogInformation(
            "Stripe webhook duplicate ignored: type={EventType} id={EventId}", stripeEvent.Type, stripeEvent.Id);
        await _metricsService.IncrementCounterAsync("stripe_webhook_events_duplicate",
            new Dictionary<string, string> { ["type"] = stripeEvent.Type });
        return StripeWebhookOutcome.Duplicate;
    }

    private Task<bool> IsMarkedAsync(string eventId, CancellationToken cancellationToken) =>
        _context.ProcessedStripeEvents.AsNoTracking().AnyAsync(e => e.EventId == eventId, cancellationToken);

    private static ProcessedStripeEvent Marker(Event stripeEvent) => new()
    {
        EventId = stripeEvent.Id,
        EventType = stripeEvent.Type,
        ProcessedAt = DateTime.UtcNow,
    };
}
