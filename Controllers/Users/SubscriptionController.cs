
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;
using SailNexus.Services;
using SailNexus.Services.Users;
using Stripe;
using Stripe.Checkout;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using SailNexus.Constants;
namespace SailNexus.Controllers.Users;

[ApiController]
[Route("api/[controller]")]
[Authorize]
[Produces("application/json")]
public class SubscriptionController : ApiControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ISubscriptionPlanService _planService;
    private readonly ISubscriptionLifecycleService _lifecycleService;
    private readonly ISubscriptionCheckoutService _checkoutService;
    private readonly IBillingAndUsageService _billingAndUsageService;
    private readonly IStripeWebhookHandler _webhookHandler;
    private readonly IUserService _userService;
    private readonly SailboatNexusContext _dbContext;
    private readonly ILogger<SubscriptionController> _logger;
    private readonly StripeApiSettings _stripeSettings;

    public SubscriptionController(
        UserManager<ApplicationUser> userManager,
        ISubscriptionPlanService planService,
        ISubscriptionLifecycleService lifecycleService,
        ISubscriptionCheckoutService checkoutService,
        IBillingAndUsageService billingAndUsageService,
        IStripeWebhookHandler webhookHandler,
        IUserService userService,
        SailboatNexusContext dbContext,
        ILogger<SubscriptionController> logger,
        StripeApiSettings stripeSettings)
    {
        _userManager = userManager;
        _planService = planService;
        _lifecycleService = lifecycleService;
        _checkoutService = checkoutService;
        _billingAndUsageService = billingAndUsageService;
        _webhookHandler = webhookHandler;
        _userService = userService;
        _dbContext = dbContext;
        _logger = logger;
        _stripeSettings = stripeSettings;
    }

    [HttpGet("plans")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<List<SubscriptionPlanDto>>>> GetSubscriptionPlans()
    {
        try
        {
            var plans = await _planService.GetAvailablePlansAsync();
            return Ok(new ApiResponse<List<SubscriptionPlanDto>>
            {
                Success = true,
                Data = plans,
                Message = "Subscription plans retrieved successfully"
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving subscription plans");
            return StatusCode(500, new ApiResponse<List<SubscriptionPlanDto>>
            {
                Success = false,
                Message = "Failed to retrieve subscription plans"
            });
        }
    }

    [HttpGet("status")]
    public async Task<ActionResult<ApiResponse<UserSubscriptionDto>>> GetSubscriptionStatus()
    {
        try
        {
            var userId = await GetCurrentUserIdAsync();
            var subscription = await _lifecycleService.GetUserSubscriptionAsync(userId);
            // S08 (FIND-101): a failed renewal is visible — inside the grace window the
            // plan is kept and the SPA warns; past it the plan reads Free and the SPA says
            // what was lost and how to get it back (update the card).
            var pastDue = await _lifecycleService.GetPastDueStateAsync(userId);

            var planId = subscription?.PlanId ?? "free";

            // W13-2: project the persisted subscription fields (id, period
            // dates, amount, trial dates, etc.) onto UserSubscriptionDto so
            // the SPA store stops synthesizing zero/empty placeholders.
            var userSubscription = new UserSubscriptionDto
            {
                Plan = planId,
                Status = subscription?.Status ?? "active",
                RenewsOn = subscription?.CurrentPeriodEnd.ToString("yyyy-MM-dd"),
                Features = _planService.GetPlanFeatures(planId),
                Id = subscription?.Id,
                CurrentPeriodStart = subscription?.CurrentPeriodStart.ToString("o"),
                CurrentPeriodEnd = subscription?.CurrentPeriodEnd.ToString("o"),
                Amount = subscription?.Amount,
                Currency = subscription?.Currency,
                IsActive = subscription?.IsActive ?? false,
                CancelAtPeriodEnd = subscription?.CancelAtPeriodEnd ?? false,
                TrialStart = subscription?.TrialStart?.ToString("o"),
                TrialEnd = subscription?.TrialEnd?.ToString("o"),
                PastDue = pastDue != null,
                PastDueStatus = pastDue?.Status,
                PastDuePlan = pastDue?.PlanId,
                GraceEndsAt = pastDue?.GraceEndsAt is { } graceEndsAt
                    ? DateTime.SpecifyKind(graceEndsAt, DateTimeKind.Utc).ToString("o")
                    : null,
                // S10 (FIND-103): a downgrade waits for the period end; the SPA names the date.
                PendingPlan = subscription?.PendingPlanId,
                PendingInterval = subscription?.PendingPlanId != null ? subscription.PendingInterval : null,
                PendingChangeAt = subscription?.PendingPlanId != null && subscription.PendingChangeAt is { } pendingAt
                    ? DateTime.SpecifyKind(pendingAt, DateTimeKind.Utc).ToString("o")
                    : null,
                // S12 (FIND-105): an admin grant is complimentary — no Stripe actions apply.
                Complimentary = subscription?.Source == SubscriptionSource.AdminGrant,
            };

            return Ok(new ApiResponse<UserSubscriptionDto>
            {
                Success = true,
                Data = userSubscription,
                Message = "Subscription status retrieved successfully"
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<UserSubscriptionDto>.Unauthorized("User not authenticated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving subscription status");
            return StatusCode(500, new ApiResponse<UserSubscriptionDto>
            {
                Success = false,
                Message = "Failed to retrieve subscription status"
            });
        }
    }

    [HttpPost("subscribe")]
    [RequiresBilling]
    public async Task<ActionResult<ApiResponse<SubscriptionResultDto>>> Subscribe(
        [FromBody] SubscribeRequestDto request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<SubscriptionResultDto>.ValidationError("Invalid request"));
            }

            var userId = await GetCurrentUserIdAsync();
            var result = await _billingAndUsageService.SubscribeUserAsync(userId, request);

            if (result.Success)
            {
                _logger.LogInformation("User {UserId} successfully subscribed to plan {PlanId}",
                    userId, request.PlanId);

                return Ok(new ApiResponse<SubscriptionResultDto>
                {
                    Success = true,
                    Data = result,
                    Message = "Successfully subscribed to plan"
                });
            }
            else
            {
                // S06: the envelope carries the service's code (PLAN_NOT_PURCHASABLE, ...).
                return BadRequest(ApiResponse<SubscriptionResultDto>.Fail(
                    result.ErrorMessage ?? "Subscription failed", result.ErrorCode));
            }
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<SubscriptionResultDto>.Unauthorized("User not authenticated"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse<SubscriptionResultDto>
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return Conflict(new ApiResponse<SubscriptionResultDto>
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during subscription for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<SubscriptionResultDto>
            {
                Success = false,
                Message = "An error occurred during subscription"
            });
        }
    }

    [HttpPost("cancel")]
    [RequiresBilling]
    public async Task<ActionResult<ApiResponse<CancellationResultDto>>> CancelSubscription(
        [FromBody] CancelSubscriptionRequestDto request)
    {
        try
        {
            var userId = await GetCurrentUserIdAsync();
            var result = await _billingAndUsageService.CancelSubscriptionAsync(userId, request);

            if (result.Success)
            {
                _logger.LogInformation("User {UserId} successfully cancelled subscription", userId);

                return Ok(new ApiResponse<CancellationResultDto>
                {
                    Success = true,
                    Data = result,
                    Message = "Subscription cancelled successfully"
                });
            }
            else if (result.ErrorCode == ComplimentaryPlanException.ErrorCode)
            {
                // S12 (FIND-105): nothing at Stripe to cancel — a conflict with the plan's kind.
                return Conflict(ApiResponse<CancellationResultDto>.Fail(
                    result.ErrorMessage ?? ComplimentaryPlanException.DefaultMessage, result.ErrorCode));
            }
            else
            {
                return BadRequest(new ApiResponse<CancellationResultDto>
                {
                    Success = false,
                    Message = result.ErrorMessage ?? "Cancellation failed"
                });
            }
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<CancellationResultDto>.Unauthorized("User not authenticated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cancelling subscription for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<CancellationResultDto>
            {
                Success = false,
                Message = "An error occurred during cancellation"
            });
        }
    }

    [HttpPut("update")]
    [RequiresBilling]
    public async Task<ActionResult<ApiResponse<SubscriptionResultDto>>> UpdateSubscription(
        [FromBody] UpdateSubscriptionRequestDto request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<SubscriptionResultDto>.ValidationError("Invalid request"));
            }

            var userId = await GetCurrentUserIdAsync();
            var result = await _billingAndUsageService.UpdateSubscriptionAsync(userId, request);

            if (result.Success)
            {
                _logger.LogInformation("User {UserId} successfully updated subscription to plan {PlanId}",
                    userId, request.NewPlanId);

                return Ok(new ApiResponse<SubscriptionResultDto>
                {
                    Success = true,
                    Data = result,
                    Message = "Subscription updated successfully"
                });
            }
            else if (result.ErrorCode == ComplimentaryPlanException.ErrorCode)
            {
                // S12 (FIND-105): a complimentary plan has no Stripe subscription to change.
                return Conflict(ApiResponse<SubscriptionResultDto>.Fail(
                    result.ErrorMessage ?? ComplimentaryPlanException.DefaultMessage, result.ErrorCode));
            }
            else
            {
                return BadRequest(ApiResponse<SubscriptionResultDto>.Fail(
                    result.ErrorMessage ?? "Update failed", result.ErrorCode));
            }
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<SubscriptionResultDto>.Unauthorized("User not authenticated"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse<SubscriptionResultDto>
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating subscription for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<SubscriptionResultDto>
            {
                Success = false,
                Message = "An error occurred during subscription update"
            });
        }
    }

    [HttpGet("billing-history")]
    public async Task<ActionResult<ApiResponse<List<BillingHistoryDto>>>> GetBillingHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        try
        {
            if (page < 1 || pageSize < 1 || pageSize > 100)
            {
                return BadRequest(ApiResponse<List<BillingHistoryDto>>.ValidationError("Invalid pagination parameters"));
            }

            var userId = await GetCurrentUserIdAsync();
            var billingHistory = await _billingAndUsageService.GetBillingHistoryAsync(userId, page, pageSize);

            return Ok(new ApiResponse<List<BillingHistoryDto>>
            {
                Success = true,
                Data = billingHistory,
                Message = "Billing history retrieved successfully"
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<List<BillingHistoryDto>>.Unauthorized("User not authenticated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving billing history for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<List<BillingHistoryDto>>
            {
                Success = false,
                Message = "Failed to retrieve billing history"
            });
        }
    }

    [HttpGet("upcoming-billing")]
    public async Task<ActionResult<ApiResponse<UpcomingBillingDto>>> GetUpcomingBilling()
    {
        try
        {
            var userId = await GetCurrentUserIdAsync();
            var upcomingBilling = await _billingAndUsageService.GetUpcomingBillingAsync(userId);

            return Ok(new ApiResponse<UpcomingBillingDto>
            {
                Success = true,
                Data = upcomingBilling,
                Message = "Upcoming billing information retrieved successfully"
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<UpcomingBillingDto>.Unauthorized("User not authenticated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving upcoming billing for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<UpcomingBillingDto>
            {
                Success = false,
                Message = "Failed to retrieve upcoming billing information"
            });
        }
    }

    // S09 (FIND-102, FIND-022): PUT /payment-method, GET /payment-methods and POST /setup-intent
    // are gone. Their customer lookup parsed the GUID user id as an int (the list was always
    // empty, updates 500'd) and the SPA fronted them with raw card inputs. Cards are managed
    // on the Stripe-hosted Customer Portal: POST /api/billing/portal-session (BillingController).

    [HttpPost("create-checkout-session")]
    [RequiresBilling]
    public async Task<ActionResult<ApiResponse<CheckoutSessionResult>>> CreateCheckoutSession(
        [FromBody] CreateCheckoutSessionRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<CheckoutSessionResult>.ValidationError("Invalid request"));
            }

            var userId = await GetCurrentUserIdAsync();
            var result = await _checkoutService.CreateCheckoutSessionAsync(
                userId,
                request.PlanId,
                request.SuccessUrl,
                request.CancelUrl,
                request.Interval);

            _logger.LogInformation("Checkout session created for user {UserId}, plan {PlanId}, interval {Interval}",
                userId, request.PlanId, request.Interval ?? BillingInterval.Month);

            return Ok(new ApiResponse<CheckoutSessionResult>
            {
                Success = true,
                Data = result,
                Message = "Checkout session created successfully"
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<CheckoutSessionResult>.Unauthorized("User not authenticated"));
        }
        catch (SubscriptionExistsException ex)
        {
            // S03 (FIND-083): one live subscription per user. The SPA routes a
            // SUBSCRIPTION_EXISTS answer to plan change instead of a new checkout.
            return Conflict(ApiResponse<CheckoutSessionResult>.Fail(
                ex.Message,
                SubscriptionExistsException.ErrorCode,
                new CheckoutSubscriptionExistsDetails(ex.CurrentPlanId, ex.CurrentStatus, ex.RequestedPlanId)));
        }
        catch (PlanNotPurchasableException ex)
        {
            // S06 (FIND-104): only public paid plans are sold.
            return BadRequest(ApiResponse<CheckoutSessionResult>.Fail(
                ex.Message, PlanNotPurchasableException.ErrorCode, new { planId = ex.PlanId }));
        }
        catch (BillingUnavailableException ex)
        {
            return RequiresBillingAttribute.Unavailable(ex.Message);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new ApiResponse<CheckoutSessionResult>
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ApiResponse<CheckoutSessionResult>
            {
                Success = false,
                Message = ex.Message
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating checkout session for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<CheckoutSessionResult>
            {
                Success = false,
                Message = "Failed to create checkout session"
            });
        }
    }

    /// <summary>
    /// Handle Stripe webhooks for subscription events.
    /// This endpoint receives all Stripe webhook events and processes them accordingly.
    /// Uses Stripe signature verification for security.
    /// </summary>
    [HttpPost("webhook")]
    [AllowAnonymous] // Stripe can't authenticate - uses signature verification instead
    public async Task<ActionResult> HandleStripeWebhook([FromServices] IStripeWebhookProcessor webhookProcessor)
    {
        var json = await new StreamReader(HttpContext.Request.Body).ReadToEndAsync();
        var stripeSignature = Request.Headers["Stripe-Signature"].FirstOrDefault();

        // The endpoint is AllowAnonymous because Stripe authenticates with
        // its signature header. A request without one is unauthenticated,
        // whatever the server's configuration state — reject it as such
        // before touching secrets, so an unsigned probe cannot learn
        // whether the webhook secret is configured.
        if (string.IsNullOrEmpty(stripeSignature))
        {
            _logger.LogWarning("Stripe webhook called without a Stripe-Signature header");
            return Unauthorized("Missing Stripe-Signature header");
        }

        // Stripe:WebhookSecret, resolved once with the rest of the Stripe
        // credentials (S01) so the simulator seam swaps it with the client.
        var webhookSecret = _stripeSettings.WebhookSecret;

        if (string.IsNullOrEmpty(webhookSecret))
        {
            _logger.LogError("Stripe webhook secret is not configured");
            return StatusCode(500, "Webhook configuration error");
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(json, stripeSignature, webhookSecret);
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe webhook signature verification failed");
            return BadRequest("Invalid signature");
        }

        // S04 (FIND-106): dispatch and the ProcessedStripeEvents marker commit in one
        // transaction; the marker's key on the event id makes a replay (sequential or
        // concurrent) a no-op acknowledged with 200 so Stripe stops retrying. A failed
        // handler commits nothing and answers 500, so Stripe's redelivery retries it.
        try
        {
            var outcome = await webhookProcessor.ProcessAsync(stripeEvent, HttpContext.RequestAborted);
            if (outcome == StripeWebhookOutcome.Processed)
            {
                _logger.LogInformation("Processed Stripe webhook event: {EventType}, ID: {EventId}",
                    stripeEvent.Type, stripeEvent.Id);
            }
            return Ok();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Error processing Stripe webhook event {EventType} id {EventId}",
                stripeEvent.Type, stripeEvent.Id);
            return StatusCode(500, "Webhook processing failed");
        }
    }

    // W1-3: deleted `/webhook/payment` and `/webhook/subscription` phantom
    // routes. Stripe only calls `/webhook` with a signed payload; the two
    // API-key-authenticated parallel routes were never reached by Stripe
    // and handled disjoint event subsets (so `invoice.payment_succeeded`
    // and `customer.subscription.created` never fired in production). All
    // events now flow through HandleStripeWebhook above.

    [HttpGet("usage")]
    public async Task<ActionResult<ApiResponse<UsageStatisticsDto>>> GetUsageStatistics()
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var user = await _userManager.FindByIdAsync(aspNetUserId);

            // Check if user is an admin - admins get full access to all features
            if (user != null)
            {
                var roles = await _userManager.GetRolesAsync(user);
                if (roles.Contains("Admin") || roles.Contains("SuperAdmin"))
                {
                    // Return full admin access - unlimited everything, all features enabled
                    var adminUsage = new UsageStatisticsDto
                    {
                        PlanName = "Admin",
                        FavoritesUsed = 0,
                        MaxFavorites = -1, // Unlimited
                        AlertsUsed = 0,
                        MaxAlerts = -1, // Unlimited
                        SavedSearchesUsed = 0,
                        MaxSavedSearches = -1, // Unlimited
                        CanUseAI = true,
                        CanUseSMS = true,
                        CanExportCSV = true,
                        CanExportExcelPdf = true,
                        CanCreateScrapers = true,
                        CanAccessAPI = true,
                        PeriodStart = DateTime.UtcNow.AddYears(-1),
                        PeriodEnd = DateTime.UtcNow.AddYears(100),
                        UsagePercentage = 0
                    };

                    return Ok(new ApiResponse<UsageStatisticsDto>
                    {
                        Success = true,
                        Data = adminUsage,
                        Message = "Admin usage statistics retrieved successfully"
                    });
                }
            }

            var userId = await GetCurrentUserIdAsync();
            var usage = await _billingAndUsageService.GetUsageStatisticsAsync(userId);

            return Ok(new ApiResponse<UsageStatisticsDto>
            {
                Success = true,
                Data = usage,
                Message = "Usage statistics retrieved successfully"
            });
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<UsageStatisticsDto>.Unauthorized("User not authenticated"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving usage statistics for user {UserId}", GetCurrentUserId());
            return StatusCode(500, new ApiResponse<UsageStatisticsDto>
            {
                Success = false,
                Message = "Failed to retrieve usage statistics"
            });
        }
    }

    [HttpGet("invoice/{invoiceId}/download")]
    [RequiresBilling]
    public async Task<ActionResult> DownloadInvoice([Required] string invoiceId)
    {
        try
        {
            var userId = await GetCurrentUserIdAsync();
            var invoice = await _webhookHandler.GetInvoiceAsync(userId, invoiceId);

            if (invoice == null)
            {
                return NotFound("Invoice not found");
            }

            return File(invoice, "application/pdf", $"invoice-{invoiceId}.pdf");
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized("User not authenticated");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading invoice {InvoiceId} for user {UserId}",
                invoiceId, GetCurrentUserId());
            return StatusCode(500, "Failed to download invoice");
        }
    }

    private async Task<int> GetCurrentUserIdAsync()
    {
        var aspNetUserId = GetRequiredCurrentUserId();
        return await _userService.GetUserIdAsync(aspNetUserId);
    }

}

// DTOs moved to separate file DTOs/Subscriptions/SubscriptionDtos.cs
