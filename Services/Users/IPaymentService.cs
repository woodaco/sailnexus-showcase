using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// One-off payments, refunds and the legacy payment webhook. <c>userId</c> is the Identity
/// (AspNetUserId) id. S09 (FIND-102): card management is not here — it lives on the
/// Stripe-hosted Customer Portal (<c>POST /api/billing/portal-session</c>).
/// </summary>
public interface IPaymentService
{
    Task<PaymentResultDto> ProcessPaymentAsync(string userId, decimal amount, string currency, string description);
    Task<PaymentResultDto> ProcessSubscriptionPaymentAsync(string userId, string subscriptionId, decimal amount);
    Task ProcessWebhookAsync(PaymentWebhookDto webhook);
    Task<RefundResultDto> ProcessRefundAsync(string paymentIntentId, decimal? amount = null, string? reason = null);
}
