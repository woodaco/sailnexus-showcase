using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Filters;
using SailNexus.Models.Subscription;
using SailNexus.Services;
using SailNexus.Services.Users;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Controllers.Billing;

/// <summary>
/// Billing endpoints exposed to the /app/billing page. Acts as a thin
/// authenticated proxy in front of the existing Stripe-facing
/// <see cref="IStripeWebhookHandler"/> so that user-agents never receive
/// raw Stripe URLs (auth + audit).
/// </summary>
[ApiController]
[Route("api/billing")]
[Authorize]
[Produces("application/json")]
public class BillingController : ApiControllerBase
{
    private readonly IStripeWebhookHandler _webhookHandler;
    private readonly IUserService _userService;
    private readonly ISubscriptionStripeContext _stripeContext;
    private readonly SailboatNexusContext _dbContext;
    private readonly ILogger<BillingController> _logger;

    public BillingController(
        IStripeWebhookHandler webhookHandler,
        IUserService userService,
        ISubscriptionStripeContext stripeContext,
        SailboatNexusContext dbContext,
        ILogger<BillingController> logger)
    {
        _webhookHandler = webhookHandler;
        _userService = userService;
        _stripeContext = stripeContext;
        _dbContext = dbContext;
        _logger = logger;
    }

    /// <summary>
    /// Stream the PDF for an invoice belonging to the calling user.
    /// The PDF is fetched from Stripe's <c>invoice.invoice_pdf</c> URL
    /// inside <see cref="IStripeWebhookHandler.GetInvoiceAsync"/>; the
    /// raw Stripe URL is never exposed to the browser.
    /// </summary>
    [HttpGet("invoices/{invoiceId}/pdf")]
    [RequiresBilling]
    [Produces("application/pdf")]
    public async Task<IActionResult> DownloadInvoicePdf([Required] string invoiceId)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            // GetInvoiceAsync verifies the invoice's Stripe customer matches
            // the calling user's StripeCustomerId and throws
            // UnauthorizedAccessException otherwise.
            var pdfBytes = await _webhookHandler.GetInvoiceAsync(userId, invoiceId);

            if (pdfBytes is null || pdfBytes.Length == 0)
            {
                return NotFound("Invoice PDF not available");
            }

            _logger.LogInformation(
                "User {UserId} downloaded invoice {InvoiceId} ({Bytes} bytes)",
                userId, invoiceId, pdfBytes.Length);

            return File(pdfBytes, "application/pdf", $"invoice-{invoiceId}.pdf");
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex,
                "Invoice PDF unavailable for invoice {InvoiceId}", invoiceId);
            return NotFound("Invoice PDF not available");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error downloading invoice {InvoiceId} for user {UserId}",
                invoiceId, GetCurrentUserId());
            return StatusCode(500, "Failed to download invoice");
        }
    }

    /// <summary>
    /// W1-9 / S07 (FIND-099): server-side verification that a Stripe Checkout
    /// session belongs to the calling user, and what it has produced so far.
    /// <list type="bullet">
    ///   <item>Ownership is proved by the session itself: the <c>user_id</c> the app
    ///   stamped into its metadata when it created the session, or (for a session
    ///   without that stamp) the user's own Stripe customer. Someone else's session
    ///   answers 404, exactly like an unknown one, so a guessed id reveals nothing.</item>
    ///   <item>The subscription row is matched on <c>session.SubscriptionId</c> — the
    ///   subscription THIS checkout created — never on the customer, which would
    ///   return an upgrader's previous plan.</item>
    ///   <item>A paid session whose row the webhook has not written yet is
    ///   <c>200 {state:"pending"}</c> carrying the plan being activated; the success
    ///   page polls until it turns <c>confirmed</c>.</item>
    ///   <item>A second checkout the webhook resolved as a duplicate (S03) is
    ///   <c>200 {state:"duplicate"}</c> with the plan that was kept.</item>
    /// </list>
    /// 409 while the session is not complete; 503 without Stripe (S06).
    /// </summary>
    [HttpGet("verify-session/{sessionId}")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<CheckoutVerificationDto>>> VerifySession(
        [Required] string sessionId,
        CancellationToken ct = default)
    {
        if (!_stripeContext.IsStripeConfigured)
        {
            // S06 (FIND-107): the same coded 503 every billing action answers.
            return RequiresBillingAttribute.Unavailable();
        }

        if (string.IsNullOrWhiteSpace(sessionId) || !sessionId.StartsWith("cs_", StringComparison.Ordinal))
        {
            return BadRequest(ApiResponse<CheckoutVerificationDto>.ValidationError(
                "sessionId must be a Stripe checkout session id (cs_*)"));
        }

        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var userId = await _userService.GetUserIdAsync(aspNetUserId);

            Stripe.Checkout.Session session;
            try
            {
                session = await _stripeContext.CheckoutSessions.GetAsync(sessionId, cancellationToken: ct);
            }
            catch (Stripe.StripeException ex) when (ex.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
            {
                return NotFound(ApiResponse<CheckoutVerificationDto>.NotFound("Checkout session not found"));
            }

            if (!await SessionBelongsToAsync(session, userId, ct))
            {
                _logger.LogWarning(
                    "User {UserId} tried to verify checkout session {SessionId}, which is not theirs",
                    userId, sessionId);
                return NotFound(ApiResponse<CheckoutVerificationDto>.NotFound("Checkout session not found"));
            }

            if (!string.Equals(session.PaymentStatus, "paid", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(session.Status, "complete", StringComparison.OrdinalIgnoreCase))
            {
                return Conflict(ApiResponse<CheckoutVerificationDto>.Fail(
                    $"Checkout session is not complete (status: {session.Status})"));
            }

            var requestedPlanId = session.Metadata?.GetValueOrDefault("plan_id");

            if (!string.IsNullOrEmpty(session.SubscriptionId))
            {
                var sub = await _dbContext.UserSubscriptions
                    .AsNoTracking()
                    .Where(s => s.UserId == userId && s.StripeSubscriptionId == session.SubscriptionId)
                    .NewestFirst()
                    .FirstOrDefaultAsync(ct);

                if (sub is not null)
                {
                    return Ok(ApiResponse<CheckoutVerificationDto>.Ok(new CheckoutVerificationDto(
                        SessionId: session.Id,
                        State: CheckoutVerificationState.Confirmed,
                        PlanId: sub.PlanId,
                        Status: sub.Status,
                        CurrentPeriodEnd: sub.CurrentPeriodEnd,
                        StripeSubscriptionId: sub.StripeSubscriptionId)));
                }
            }

            // S03: a second checkout completed while another subscription was live; the
            // webhook cancelled the new one and kept the old. Its history row names this session.
            var sessionMarker = System.Text.Json.JsonSerializer.Serialize(session.Id);
            var duplicate = await _dbContext.SubscriptionHistories
                .AsNoTracking()
                .Where(h => h.UserId == userId
                            && h.EventType == "duplicate_subscription_canceled"
                            && h.Metadata != null
                            && h.Metadata.Contains(sessionMarker))
                .Select(h => new { h.NewPlanId, h.SubscriptionId })
                .FirstOrDefaultAsync(ct);
            if (duplicate is not null)
            {
                var kept = await _dbContext.UserSubscriptions
                    .AsNoTracking()
                    .Where(s => s.Id == duplicate.SubscriptionId && s.UserId == userId)
                    .FirstOrDefaultAsync(ct);
                return Ok(ApiResponse<CheckoutVerificationDto>.Ok(new CheckoutVerificationDto(
                    SessionId: session.Id,
                    State: CheckoutVerificationState.Duplicate,
                    PlanId: kept?.PlanId ?? duplicate.NewPlanId ?? requestedPlanId ?? string.Empty,
                    Status: kept?.Status ?? string.Empty,
                    CurrentPeriodEnd: kept?.CurrentPeriodEnd,
                    StripeSubscriptionId: kept?.StripeSubscriptionId)));
            }

            // Paid, but the checkout.session.completed webhook has not written the row yet.
            return Ok(ApiResponse<CheckoutVerificationDto>.Ok(new CheckoutVerificationDto(
                SessionId: session.Id,
                State: CheckoutVerificationState.Pending,
                PlanId: requestedPlanId ?? string.Empty,
                Status: CheckoutVerificationState.Pending,
                CurrentPeriodEnd: null,
                StripeSubscriptionId: null)));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<CheckoutVerificationDto>.Unauthorized("Authentication required"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verifying checkout session {SessionId}", sessionId);
            return StatusCode(500, ApiResponse<CheckoutVerificationDto>.InternalError(
                "Failed to verify checkout session"));
        }
    }

    /// <summary>
    /// S09 (FIND-102, FIND-022): opens the Stripe Customer Portal for the calling user, where
    /// they add, replace and remove cards and see their invoices. Card data only ever goes to
    /// Stripe's own page; the SPA renders no card inputs.
    /// <list type="bullet">
    ///   <item>The Stripe customer is resolved from the caller's own subscription rows, keyed
    ///   by their AspNetUserId (live subscription first, then the newest Stripe-backed row).
    ///   Admin grants carry no Stripe customer and never match. The old payment-method
    ///   endpoints parsed the GUID user id as an int and never found a customer.</item>
    ///   <item><c>returnUrl</c> must be an <c>/app/billing</c> URL on an origin the SPA's CORS
    ///   policy allows, so a portal session cannot be minted to bounce the user elsewhere.</item>
    /// </list>
    /// 200 <c>{ url }</c>; 400 for a bad return URL; 409 <c>NO_BILLING_ACCOUNT</c> when the user
    /// has never had a Stripe-backed subscription; 502 <c>BILLING_PORTAL_FAILED</c> when Stripe
    /// refuses (e.g. the portal is not configured in the Stripe dashboard); 503 without Stripe.
    /// </summary>
    [HttpPost("portal-session")]
    [RequiresBilling]
    public async Task<ActionResult<ApiResponse<BillingPortalSessionDto>>> CreatePortalSession(
        [FromBody] BillingPortalSessionRequest request,
        [FromServices] ICorsPolicyProvider corsPolicyProvider,
        CancellationToken ct = default)
    {
        if (!_stripeContext.IsStripeConfigured)
        {
            return RequiresBillingAttribute.Unavailable();
        }

        if (!await IsAllowedReturnUrlAsync(request?.ReturnUrl, corsPolicyProvider))
        {
            return BadRequest(ApiResponse<BillingPortalSessionDto>.ValidationError(
                "returnUrl must be an absolute /app/billing URL on this application's origin"));
        }

        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var customerId = await ResolveStripeCustomerIdAsync(aspNetUserId, ct);
            if (customerId is null)
            {
                return Conflict(ApiResponse<BillingPortalSessionDto>.Fail(
                    NoBillingAccountMessage, NoBillingAccountCode));
            }

            Stripe.BillingPortal.Session session;
            try
            {
                session = await _stripeContext.BillingPortalSessions.CreateAsync(
                    new Stripe.BillingPortal.SessionCreateOptions
                    {
                        Customer = customerId,
                        ReturnUrl = request!.ReturnUrl,
                    },
                    cancellationToken: ct);
            }
            catch (Stripe.StripeException ex)
            {
                _logger.LogError(ex,
                    "Stripe refused a billing portal session for customer {CustomerId}: {StripeCode} {StripeMessage}",
                    customerId, ex.StripeError?.Code, ex.StripeError?.Message);
                return StatusCode(StatusCodes.Status502BadGateway, ApiResponse<BillingPortalSessionDto>.Fail(
                    BillingPortalFailedMessage, BillingPortalFailedCode));
            }

            _logger.LogInformation(
                "Opened billing portal session {PortalSessionId} for user {AspNetUserId} (customer {CustomerId})",
                session.Id, aspNetUserId, customerId);

            return Ok(ApiResponse<BillingPortalSessionDto>.Ok(new BillingPortalSessionDto(session.Url)));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<BillingPortalSessionDto>.Unauthorized("Authentication required"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error opening the billing portal");
            return StatusCode(500, ApiResponse<BillingPortalSessionDto>.InternalError(
                "Failed to open the billing portal"));
        }
    }

    /// <summary>409 code: the caller has no Stripe customer to open a portal for.</summary>
    public const string NoBillingAccountCode = "NO_BILLING_ACCOUNT";

    /// <summary>502 code: Stripe refused to create the portal session.</summary>
    public const string BillingPortalFailedCode = "BILLING_PORTAL_FAILED";

    private const string NoBillingAccountMessage =
        "You don't have a billing account yet. Choose a paid plan to add a payment method.";

    private const string BillingPortalFailedMessage =
        "We couldn't open the secure billing portal right now. Nothing was changed; please try again shortly.";

    private const string BillingReturnPath = "/app/billing";

    /// <summary>
    /// The Stripe customer behind the caller's subscription rows (Source = Stripe only),
    /// keyed by AspNetUserId: the live subscription's customer, else the newest one's.
    /// Null when the caller has never had a Stripe-backed subscription.
    /// </summary>
    private async Task<string?> ResolveStripeCustomerIdAsync(string aspNetUserId, CancellationToken ct)
    {
        var rows = _dbContext.UserSubscriptions.AsNoTracking().Where(s => s.AspNetUserId == aspNetUserId);

        return await rows.LiveSubscriptions().StripeCustomerRows()
                   .Select(s => s.StripeCustomerId).FirstOrDefaultAsync(ct)
               ?? await rows.StripeCustomerRows()
                   .Select(s => s.StripeCustomerId).FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// An absolute http(s) URL whose path is the billing page and whose origin the SPA's CORS
    /// policy admits — the same rule that decides which origins may call this API at all.
    /// </summary>
    private async Task<bool> IsAllowedReturnUrlAsync(string? returnUrl, ICorsPolicyProvider corsPolicyProvider)
    {
        if (string.IsNullOrWhiteSpace(returnUrl)
            || !Uri.TryCreate(returnUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
            || !string.IsNullOrEmpty(uri.UserInfo)
            || !(uri.AbsolutePath == BillingReturnPath || uri.AbsolutePath.StartsWith(BillingReturnPath + "/", StringComparison.Ordinal)))
        {
            return false;
        }

        var policy = await corsPolicyProvider.GetPolicyAsync(HttpContext, PolicyNames.SvelteFrontend);
        return policy is not null && policy.IsOriginAllowed(uri.GetLeftPart(UriPartial.Authority));
    }

    /// <summary>
    /// The session is the caller's when the app stamped the caller's user id into it at
    /// creation (<c>SubscriptionCheckoutService</c>), or — only for a session without that
    /// stamp — when it was opened for the caller's own Stripe customer. A stamp naming
    /// someone else is never overridden by a customer match.
    /// </summary>
    private async Task<bool> SessionBelongsToAsync(Stripe.Checkout.Session session, int userId, CancellationToken ct)
    {
        if (session.Metadata is not null && session.Metadata.TryGetValue("user_id", out var stamped))
        {
            return int.TryParse(stamped, out var stampedUserId) && stampedUserId == userId;
        }

        if (string.IsNullOrEmpty(session.CustomerId))
        {
            return false;
        }

        var customerId = session.CustomerId;
        return await _dbContext.Users.AsNoTracking().AnyAsync(u => u.Id == userId && u.StripeCustomerId == customerId, ct)
            || await _dbContext.UserSubscriptions.AsNoTracking().AnyAsync(s => s.UserId == userId && s.StripeCustomerId == customerId, ct);
    }
}

/// <summary>
/// W1-9: response shape for <c>GET /api/billing/verify-session/{sessionId}</c>.
/// Carries only the fields the success page needs — never raw Stripe
/// internals or another customer's data.
/// </summary>
/// <param name="State">
/// <c>confirmed</c> — the subscription this checkout created is recorded (plan, status and
/// period are the row's); <c>pending</c> — paid, the webhook has not recorded it yet (plan is
/// the one being activated, period unknown); <c>duplicate</c> — the checkout's subscription was
/// cancelled because another was already live (plan is the kept one).
/// </param>
public sealed record CheckoutVerificationDto(
    string SessionId,
    string State,
    string PlanId,
    string Status,
    DateTime? CurrentPeriodEnd,
    string? StripeSubscriptionId);

/// <summary>S07: the values of <see cref="CheckoutVerificationDto.State"/>.</summary>
public static class CheckoutVerificationState
{
    public const string Confirmed = "confirmed";
    public const string Pending = "pending";
    public const string Duplicate = "duplicate";
}

/// <summary>S09: body of <c>POST /api/billing/portal-session</c>.</summary>
/// <param name="ReturnUrl">Where Stripe sends the user back: the SPA's <c>/app/billing</c> URL.</param>
public sealed record BillingPortalSessionRequest(string? ReturnUrl);

/// <summary>S09: the Stripe-hosted Customer Portal URL to send the browser to (single use, short-lived).</summary>
public sealed record BillingPortalSessionDto(string Url);
