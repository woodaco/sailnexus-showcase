using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;

namespace SailNexus.Services.Users;

/// <summary>
/// W1-3: post-consolidation, this service only owns the per-user
/// invoice-PDF download. The legacy <c>ProcessWebhookAsync</c> +
/// <c>HandleSubscription*</c> / <c>HandlePayment*</c> / <c>HandleTrialWillEnd</c>
/// helpers were unreachable (Stripe never called the
/// <c>/api/subscription/webhook/subscription</c> API-key route) and are
/// gone; all webhook traffic now lands at the signed
/// <c>SubscriptionController.HandleStripeWebhook</c> endpoint which
/// dispatches into <see cref="ISubscriptionCheckoutService"/>.
/// </summary>
public sealed class StripeWebhookHandler : IStripeWebhookHandler
{
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly SailboatNexusContext _context;
    private readonly IMetricsService _metricsService;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ISubscriptionStripeContext _stripe;

    public StripeWebhookHandler(
        IStructuredLoggingService structuredLogging,
        SailboatNexusContext context,
        IMetricsService metricsService,
        IHttpClientFactory httpClientFactory,
        ISubscriptionStripeContext stripe)
    {
        _structuredLogging = structuredLogging;
        _context = context;
        _metricsService = metricsService;
        _httpClientFactory = httpClientFactory;
        _stripe = stripe;
    }

    public async Task<byte[]> GetInvoiceAsync(int userId, string invoiceId)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        try
        {
            // S02 review: ownership is checked against every Stripe customer the
            // user has had (Source=Stripe rows only) — never an admin grant's
            // synthetic admin_… id, and never just whichever row happens to be first.
            var customerIds = await _context.UserSubscriptions
                .Where(s => s.UserId == userId)
                .StripeCustomerRows()
                .Select(s => s.StripeCustomerId)
                .Distinct()
                .ToListAsync();

            if (customerIds.Count == 0)
            {
                throw new UnauthorizedAccessException("User does not have access to this invoice");
            }

            var invoice = await _stripe.Invoices.GetAsync(invoiceId);

            // Verify the invoice belongs to the user.
            var invoiceCustomerId = invoice.CustomerId ?? invoice.Customer?.Id;
            if (string.IsNullOrEmpty(invoiceCustomerId) || !customerIds.Contains(invoiceCustomerId))
            {
                throw new UnauthorizedAccessException("User does not have access to this invoice");
            }

            if (string.IsNullOrEmpty(invoice.InvoicePdf))
            {
                throw new InvalidOperationException("Invoice PDF not available");
            }

            using var httpClient = _httpClientFactory.CreateClient();
            var pdfBytes = await httpClient.GetByteArrayAsync(invoice.InvoicePdf);

            await _metricsService.IncrementCounterAsync("invoice_downloads");

            return pdfBytes;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("invoice_download_errors");
            _structuredLogging.LogError(ex, "GetInvoice", "StripeWebhookHandler",
                $"Error downloading invoice {invoiceId} for user {userId}");
            throw;
        }
    }

}
