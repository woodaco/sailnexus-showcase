namespace SailNexus.Models.Enums;

/// <summary>
/// Stripe webhook event type constants.
/// These must be exact strings matching the Stripe SDK event types.
/// </summary>
public static class StripeEventTypes
{
    public const string CheckoutSessionCompleted = "checkout.session.completed";
    public const string CustomerSubscriptionCreated = "customer.subscription.created";
    public const string CustomerSubscriptionUpdated = "customer.subscription.updated";
    public const string CustomerSubscriptionDeleted = "customer.subscription.deleted";
    public const string CustomerSubscriptionTrialWillEnd = "customer.subscription.trial_will_end";
    public const string InvoicePaymentSucceeded = "invoice.payment_succeeded";
    public const string InvoicePaymentFailed = "invoice.payment_failed";
    public const string PaymentIntentSucceeded = "payment_intent.succeeded";
    public const string PaymentIntentPaymentFailed = "payment_intent.payment_failed";
    public const string ChargeRefunded = "charge.refunded";
    public const string CustomerDeleted = "customer.deleted";

    // S10 (FIND-103): a schedule carrying a pending downgrade stopped managing its
    // subscription before the change took effect (undone in the Stripe dashboard, or the
    // subscription ended).
    public const string SubscriptionScheduleReleased = "subscription_schedule.released";
    public const string SubscriptionScheduleCanceled = "subscription_schedule.canceled";
}
