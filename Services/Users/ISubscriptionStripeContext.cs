using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// Shared Stripe wiring used by every narrow subscription service produced by
/// the T-0688 split of the old SubscriptionManagementService god-class:
/// configuration flags, lazily-allocated Stripe SDK service handles, the
/// one-time product-initialisation gate, and the helpers that resolve a
/// Stripe customer / price for a given user or plan id. Scoped — every
/// per-request narrow service gets the same context.
/// </summary>
public interface ISubscriptionStripeContext
{
    bool IsStripeConfigured { get; }
    string StripeWebhookSecret { get; }
    TimeSpan CacheTimeout { get; }

    SubscriptionService Subscriptions { get; }
    CustomerService Customers { get; }
    ProductService Products { get; }
    PriceService Prices { get; }
    InvoiceService Invoices { get; }
    PaymentMethodService PaymentMethods { get; }
    Stripe.Checkout.SessionService CheckoutSessions { get; }

    /// <summary>
    /// S09 (FIND-102): Stripe Customer Portal sessions — the Stripe-hosted page where a
    /// customer adds, replaces and removes cards (and sees invoices). The app never renders
    /// card inputs of its own.
    /// </summary>
    Stripe.BillingPortal.SessionService BillingPortalSessions { get; }

    /// <summary>
    /// S10 (FIND-103): Subscription Schedules — how a downgrade waits for the end of the
    /// paid period: a schedule's next phase switches the price at <c>current_period_end</c>.
    /// </summary>
    SubscriptionScheduleService SubscriptionSchedules { get; }

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> if Stripe credentials are
    /// not configured (i.e. the missing-key warning fired at startup).
    /// </summary>
    void EnsureConfigured();

    /// <summary>
    /// One-shot (process-wide) Stripe product / price upsert so every plan
    /// in <see cref="SubscriptionPlanCatalog.PredefinedPlans"/> has a matching
    /// Stripe Product + one recurring Price per catalog interval before any checkout/subscription
    /// path runs.
    /// </summary>
    Task EnsureInitializedAsync();

    /// <summary>
    /// Looks up an existing Stripe customer linked to the user via any prior
    /// <c>UserSubscription</c> row; creates a new one otherwise.
    /// </summary>
    Task<Customer> GetOrCreateStripeCustomerAsync(Models.User user);

    /// <summary>
    /// S05 (FIND-082): the active Stripe price id that is exactly the catalog price of
    /// <paramref name="planId"/> for <paramref name="interval"/> (a normalised
    /// <see cref="BillingInterval"/>: same interval, amount and currency); null when the plan
    /// is not sold on that interval or Stripe has no such price. Cached per plan + interval
    /// via <see cref="Infrastructure.ICacheService"/>.
    /// </summary>
    Task<string?> GetStripePriceIdAsync(string planId, string interval = BillingInterval.Month);

    /// <summary>
    /// S04 (FIND-106): the catalog plan a Stripe price belongs to, read from the
    /// <c>plan_id</c> metadata on the price or its product at Stripe; null when the price is
    /// unknown to Stripe or maps to no catalog plan. Cached per price.
    /// </summary>
    Task<string?> ResolvePlanIdForPriceAsync(string priceId, string? productId);
}
