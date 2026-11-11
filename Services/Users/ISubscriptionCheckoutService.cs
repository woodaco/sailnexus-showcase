using SailNexus.DTOs.Notifications;
using Stripe.Checkout;

namespace SailNexus.Services.Users;

/// <summary>
/// Stripe Checkout-flow surface: create a Stripe Checkout Session for a
/// plan + handle the typed Stripe.NET event objects that the SPA-driven
/// webhook endpoint <c>SubscriptionController.HandleStripeWebhook</c>
/// dispatches. Replaces the corresponding slice of the old
/// <c>ISubscriptionService</c> god-interface (formerly served by
/// <c>SubscriptionManagementService.Checkout.cs</c>).
/// </summary>
public interface ISubscriptionCheckoutService
{
    /// <summary>
    /// Creates a Stripe Checkout Session for <paramref name="planId"/> billed every
    /// <paramref name="interval"/> ("month" when null; see <see cref="BillingInterval.Normalize"/>).
    /// Throws <see cref="ArgumentException"/> for an unknown plan or interval, or an interval
    /// the plan is not sold on (S05, FIND-082).
    /// </summary>
    Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        int userId, string planId, string successUrl, string cancelUrl, string? interval = null);

    Task HandleCheckoutSessionCompletedAsync(Session session);
    Task HandleSubscriptionCreatedAsync(Stripe.Subscription subscription);
    Task HandleSubscriptionUpdatedAsync(Stripe.Subscription subscription);
    Task HandleSubscriptionDeletedAsync(Stripe.Subscription subscription);
    Task HandlePaymentSucceededAsync(Stripe.Invoice invoice);
    Task HandlePaymentFailedAsync(Stripe.Invoice invoice);
    Task HandleTrialWillEndAsync(Stripe.Subscription subscription);
    Task HandleCustomerDeletedAsync(Stripe.Customer customer);

    /// <summary>
    /// S10 (FIND-103): <c>subscription_schedule.released</c> / <c>.canceled</c>. When the
    /// schedule is the one carrying a row's pending downgrade, the downgrade will not happen:
    /// the pending change is cleared. Any other schedule is ignored.
    /// </summary>
    Task HandleSubscriptionScheduleEndedAsync(Stripe.SubscriptionSchedule schedule);
}
