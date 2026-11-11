namespace SailNexus.Services.Users;

/// <summary>
/// W1-3: post-consolidation, this interface only owns the per-user
/// invoice-PDF download. The legacy <c>ProcessWebhookAsync</c> method
/// (which lived behind a phantom <c>/api/subscription/webhook/subscription</c>
/// API-key route that Stripe never actually called) is gone — all real
/// Stripe webhook traffic now flows through
/// <c>SubscriptionController.HandleStripeWebhook</c> → typed
/// <see cref="ISubscriptionCheckoutService"/> handlers, signature-verified
/// and idempotency-guarded by <c>ProcessedStripeEvents</c>.
/// </summary>
public interface IStripeWebhookHandler
{
    Task<byte[]> GetInvoiceAsync(int userId, string invoiceId);
}
