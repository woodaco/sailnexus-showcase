using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// Concrete <see cref="IBillingAndUsageService"/> — preserves the
/// god-class billing-history retrieval (Stripe invoice list filtered to
/// paid + mapped to <see cref="BillingHistoryDto"/>), the usage-statistics
/// path (read-through against the shared <see cref="ISubscriptionUsageTracker"/>
/// cache, DB counts on miss), upcoming-invoice computation (Stripe
/// <c>InvoiceService.UpcomingAsync</c> with the
/// <c>invoice_upcoming_none</c> swallow), and the three controller-DTO
/// wrappers that translate request DTOs into
/// <see cref="ISubscriptionLifecycleService"/> calls and map errors back
/// to result envelopes with the original <c>STRIPE_ERROR_*</c> error codes.
/// </summary>
public sealed class BillingAndUsageService : IBillingAndUsageService
{
    private readonly ILogger<BillingAndUsageService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly SailboatNexusContext _context;
    private readonly IMetricsService _metricsService;
    private readonly ISubscriptionStripeContext _stripe;
    private readonly ISubscriptionLifecycleService _lifecycle;
    private readonly ISubscriptionUsageTracker _usageTracker;

    public BillingAndUsageService(
        ILogger<BillingAndUsageService> logger,
        IStructuredLoggingService structuredLogging,
        SailboatNexusContext context,
        IMetricsService metricsService,
        ISubscriptionStripeContext stripe,
        ISubscriptionLifecycleService lifecycle,
        ISubscriptionUsageTracker usageTracker)
    {
        _logger = logger;
        _structuredLogging = structuredLogging;
        _context = context;
        _metricsService = metricsService;
        _stripe = stripe;
        _lifecycle = lifecycle;
        _usageTracker = usageTracker;
    }

    public async Task<List<BillingHistoryDto>> GetBillingHistoryAsync(int userId)
    {
        if (!_stripe.IsStripeConfigured) return new List<BillingHistoryDto>();

        try
        {
            // S02 review: the user's Stripe customer comes from their newest
            // Source=Stripe row — never an (ended) admin grant's synthetic id.
            var subscription = await _context.UserSubscriptions
                .Where(s => s.UserId == userId)
                .StripeCustomerRows()
                .FirstOrDefaultAsync();

            if (subscription == null)
            {
                return new List<BillingHistoryDto>();
            }

            var invoices = await _stripe.Invoices.ListAsync(new InvoiceListOptions
            {
                Customer = subscription.StripeCustomerId,
                Limit = 100,
                Status = "paid"
            });

            var history = invoices.Select(invoice => new BillingHistoryDto
            {
                Id = invoice.Id,
                Date = invoice.Created,
                Amount = (decimal)(invoice.AmountPaid / 100.0), // cents → dollars
                Currency = invoice.Currency.ToUpper(),
                Status = invoice.Status,
                Description = invoice.Lines?.Data?.FirstOrDefault()?.Description ?? "Subscription payment",
                InvoiceUrl = invoice.HostedInvoiceUrl,
                DownloadUrl = invoice.InvoicePdf,
                InvoiceNumber = invoice.Number,
                PeriodStart = invoice.PeriodStart,
                PeriodEnd = invoice.PeriodEnd,
                Subtotal = (decimal)(invoice.Subtotal / 100.0),
                Tax = (decimal)((invoice.Tax ?? 0) / 100.0),
                Total = (decimal)(invoice.Total / 100.0)
            }).OrderByDescending(h => h.Date).ToList();

            await _metricsService.IncrementCounterAsync("billing_history_retrieved");

            return history;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("billing_history_errors");
            _structuredLogging.LogError(ex, "GetBillingHistory", "BillingAndUsageService",
                $"Error fetching billing history for user {userId}");
            return new List<BillingHistoryDto>();
        }
    }

    public async Task<List<BillingHistoryDto>> GetBillingHistoryAsync(int userId, int page, int pageSize)
    {
        var allHistory = await GetBillingHistoryAsync(userId);

        return allHistory
            .OrderByDescending(h => h.Date)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToList();
    }

    public async Task<UsageStatisticsDto> GetUsageStatisticsAsync(int userId)
    {
        try
        {
            var subscription = await _lifecycle.GetUserSubscriptionAsync(userId);

            // No active subscription row means the user is on the implicit Free
            // plan — the same convention used everywhere else
            // (SubscriptionEnforcementService / SubscriptionController:
            // `subscription?.PlanId ?? "free"`). Returning an empty DTO here was
            // rendering every free user a misleading "0 / 0 — limit reached"
            // usage card even though the Free plan grants real quotas.
            var planId = subscription?.PlanId ?? "free";
            var plan = SubscriptionPlanCatalog.ResolveEntitlementPlan(planId)
                       ?? SubscriptionPlanCatalog.PredefinedPlans.GetValueOrDefault("free");
            if (plan == null)
            {
                return new UsageStatisticsDto();
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                throw new ArgumentException($"User not found: {userId}");
            }

            var usageMetrics = await GetUserUsageMetricsAsync(user.AspNetUserId);

            var dto = new UsageStatisticsDto
            {
                PlanName = plan.Name,
                FavoritesUsed = usageMetrics.FavoritesUsed,
                MaxFavorites = plan.MaxFavorites,
                AlertsUsed = usageMetrics.AlertsUsed,
                MaxAlerts = plan.MaxAlerts,
                SavedSearchesUsed = usageMetrics.SavedSearchesUsed,
                MaxSavedSearches = plan.MaxSavedSearches,
                CanUseAI = plan.CanUseAI,
                CanUseSMS = plan.CanUseSMS,
                CanExportCSV = plan.CanExportCSV,
                CanExportExcelPdf = plan.CanExportExcelPdf,
                CanCreateScrapers = plan.CanCreateScrapers,
                CanAccessAPI = plan.CanAccessAPI,
                // Free users have no billing period; leave the period at default
                // so the client suppresses the "Resets …" label for them.
                PeriodStart = subscription?.CurrentPeriodStart ?? default,
                PeriodEnd = subscription?.CurrentPeriodEnd ?? default,
                UsagePercentage = CalculateUsagePercentage(usageMetrics, plan)
            };

            await _metricsService.IncrementCounterAsync("usage_statistics_retrieved");

            return dto;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("usage_statistics_errors");
            _structuredLogging.LogError(ex, "GetUsageStatistics", "BillingAndUsageService",
                $"Error fetching usage statistics for user {userId}");
            throw;
        }
    }

    public async Task<UpcomingBillingDto> GetUpcomingBillingAsync(int userId)
    {
        try
        {
            var subscription = await _lifecycle.GetUserSubscriptionAsync(userId);
            if (subscription == null || !subscription.IsActive)
            {
                throw new InvalidOperationException("No active subscription found");
            }

            var dbSubscription = await _context.UserSubscriptions
                .Where(s => s.UserId == userId)
                .ActiveSubscriptions()
                .NewestFirst()
                .FirstAsync();

            // S02 review: only a Stripe-sourced row has a customer Stripe knows. An
            // admin grant carries a synthetic admin_<id> customer; asking Stripe about
            // it fails with resource_missing (not invoice_upcoming_none), so a
            // grant-only user gets the local period and amount instead.
            Stripe.Invoice? upcomingInvoice = null;
            if (_stripe.IsStripeConfigured
                && dbSubscription.Source == SubscriptionSource.Stripe
                && !string.IsNullOrEmpty(dbSubscription.StripeCustomerId))
            {
                try
                {
                    upcomingInvoice = await _stripe.Invoices.UpcomingAsync(new UpcomingInvoiceOptions
                    {
                        Customer = dbSubscription.StripeCustomerId
                    });
                }
                catch (StripeException ex) when (ex.StripeError?.Code == "invoice_upcoming_none")
                {
                    // No upcoming invoice — subscription might be canceled or in trial.
                }
            }

            var plan = SubscriptionPlanCatalog.ResolveEntitlementPlan(subscription.PlanId);

            return new UpcomingBillingDto
            {
                NextBillingDate = upcomingInvoice?.PeriodEnd ?? subscription.CurrentPeriodEnd,
                Amount = upcomingInvoice != null
                    ? (decimal)(upcomingInvoice.AmountDue / 100.0)
                    : subscription.Amount,
                Currency = subscription.Currency,
                // S05 (FIND-082): the row's real interval, not a hardcoded "monthly".
                Description = $"{plan?.Name ?? subscription.PlanId} Plan - {(subscription.Interval == Services.Users.BillingInterval.Year ? "Annual" : "Monthly")}",
                PlanName = plan?.Name ?? subscription.PlanId,
                BillingInterval = Services.Users.BillingInterval.Describe(subscription.Interval),
                SubtotalAmount = upcomingInvoice != null
                    ? (decimal)(upcomingInvoice.Subtotal / 100.0)
                    : subscription.Amount,
                TaxAmount = upcomingInvoice != null
                    ? (decimal)((upcomingInvoice.Tax ?? 0) / 100.0)
                    : 0m,
                AutoRenewal = !subscription.CancelAtPeriodEnd,
                DaysUntilDue = (int)(subscription.CurrentPeriodEnd - DateTime.UtcNow).TotalDays,
                ProrationAmount = upcomingInvoice?.Lines?.Data?
                    .Where(line => line.Proration)
                    .Sum(line => line.Amount / 100.0m) ?? 0m
            };
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("upcoming_billing_errors");
            _structuredLogging.LogError(ex, "GetUpcomingBilling", "BillingAndUsageService",
                $"Error fetching upcoming billing for user {userId}");
            throw;
        }
    }

    public async Task<SubscriptionResultDto> SubscribeUserAsync(int userId, SubscribeRequestDto request)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        try
        {
            var subscription = await _lifecycle.CreateSubscriptionAsync(userId, new CreateSubscriptionRequest
            {
                PlanId = request.PlanId,
                PaymentMethodId = request.PaymentMethodId,
                // S05 (FIND-082): AnnualBilling used to be accepted and ignored.
                Interval = request.AnnualBilling ? BillingInterval.Year : BillingInterval.Month,
                Metadata = request.Metadata
            });

            return new SubscriptionResultDto
            {
                Success = true,
                SubscriptionId = subscription.Id,
                Subscription = subscription,
                NextBillingDate = subscription.CurrentPeriodEnd,
                ClientSecret = subscription.ClientSecret
            };
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_signup_errors");
            _logger.LogError(ex, "Error subscribing user {UserId}", userId);

            return new SubscriptionResultDto
            {
                Success = false,
                ErrorMessage = ex.Message,
                ErrorCode = ex switch
                {
                    PlanNotPurchasableException => PlanNotPurchasableException.ErrorCode,
                    BillingUnavailableException => BillingUnavailableException.ErrorCode,
                    ArgumentException => "INVALID_PLAN",
                    InvalidOperationException => "ALREADY_SUBSCRIBED",
                    StripeException stripeEx => $"STRIPE_ERROR_{stripeEx.StripeError?.Code?.ToUpper()}",
                    _ => "SUBSCRIPTION_FAILED"
                }
            };
        }
    }

    public async Task<CancellationResultDto> CancelSubscriptionAsync(int userId, CancelSubscriptionRequestDto request)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        try
        {
            var subscription = await _lifecycle.GetUserSubscriptionAsync(userId);
            if (subscription == null)
            {
                throw new InvalidOperationException("No active subscription found");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                throw new ArgumentException($"User not found: {userId}");
            }

            // W13-3: forward the user-supplied reason so the lifecycle
            // service can persist it on the SubscriptionHistory row and
            // mirror it onto Stripe's subscription metadata.
            var success = await _lifecycle.CancelSubscriptionAsync(userId, request.CancelImmediately, request.Reason);

            return new CancellationResultDto
            {
                Success = success,
                CancellationDate = DateTime.UtcNow,
                ServiceEndDate = request.CancelImmediately
                    ? DateTime.UtcNow
                    : subscription.CurrentPeriodEnd,
                CancellationReason = request.Reason ?? "User requested",
                AccessUntilPeriodEnd = !request.CancelImmediately,
                RefundAmount = request.CancelImmediately
                    ? await CalculateRefundAmountAsync(userId)
                    : 0m
            };
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_cancellation_request_errors");
            _logger.LogError(ex, "Error canceling subscription for user {UserId}", userId);

            return new CancellationResultDto
            {
                Success = false,
                ErrorMessage = ex.Message,
                ErrorCode = ex switch
                {
                    ComplimentaryPlanException => ComplimentaryPlanException.ErrorCode,
                    InvalidOperationException => "NO_SUBSCRIPTION",
                    StripeException stripeEx => $"STRIPE_ERROR_{stripeEx.StripeError?.Code?.ToUpper()}",
                    _ => "CANCELLATION_FAILED"
                }
            };
        }
    }

    public async Task<SubscriptionResultDto> UpdateSubscriptionAsync(int userId, UpdateSubscriptionRequestDto request)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        try
        {
            var subscription = await _lifecycle.UpdateSubscriptionAsync(userId, new UpdateSubscriptionRequest
            {
                PlanId = request.NewPlanId,
                Interval = request.AnnualBilling switch
                {
                    true => BillingInterval.Year,
                    false => BillingInterval.Month,
                    null => null,
                },
                CancelAtPeriodEnd = request.CancelAtPeriodEnd,
                Metadata = request.Metadata
            });

            return new SubscriptionResultDto
            {
                Success = true,
                SubscriptionId = subscription.Id,
                Subscription = subscription,
                NextBillingDate = subscription.CurrentPeriodEnd
            };
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_update_request_errors");
            _logger.LogError(ex, "Error updating subscription for user {UserId}", userId);

            return new SubscriptionResultDto
            {
                Success = false,
                ErrorMessage = ex.Message,
                ErrorCode = ex switch
                {
                    PlanNotPurchasableException => PlanNotPurchasableException.ErrorCode,
                    BillingUnavailableException => BillingUnavailableException.ErrorCode,
                    ComplimentaryPlanException => ComplimentaryPlanException.ErrorCode,
                    ArgumentException => "INVALID_PLAN",
                    InvalidOperationException => "NO_SUBSCRIPTION",
                    StripeException stripeEx => $"STRIPE_ERROR_{stripeEx.StripeError?.Code?.ToUpper()}",
                    _ => "UPDATE_FAILED"
                }
            };
        }
    }

    // Per-request usage-metrics read-through against the shared cache.
    // Identical computation to the god-class's GetUserUsageMetrics: cache
    // hit → return; miss → resolve User by AspNetUserId, return empty if no
    // active subscription, otherwise count favorites/alerts/saved-searches
    // for the User.Id and stash in the cache.
    private async Task<UserUsageMetrics> GetUserUsageMetricsAsync(string aspNetUserId)
    {
        var cached = _usageTracker.TryGet(aspNetUserId);
        if (cached != null) return cached;

        var user = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId);
        if (user == null) return new UserUsageMetrics();

        // Favorites/alerts/saved-searches exist independently of a paid
        // subscription, so count them for free users too — bailing on a null
        // subscription previously zeroed every free user's real usage.
        var metrics = new UserUsageMetrics
        {
            UserId = aspNetUserId,
            FavoritesUsed = await _context.UserFavorites.CountAsync(uf => uf.UserId == user.Id),
            AlertsUsed = await _context.AlertSubscriptions.CountAsync(s => s.UserId == user.Id && s.IsActive),
            SavedSearchesUsed = await _context.SavedSearches.CountAsync(ss => ss.UserId == user.Id),
            LastUpdated = DateTime.UtcNow
        };

        _usageTracker.Set(aspNetUserId, metrics);
        return metrics;
    }

    private static decimal CalculateUsagePercentage(UserUsageMetrics usage, SubscriptionPlanConfiguration plan)
    {
        var percentages = new List<decimal>();

        if (plan.MaxFavorites > 0)
        {
            percentages.Add((decimal)usage.FavoritesUsed / plan.MaxFavorites * 100);
        }

        if (plan.MaxAlerts > 0)
        {
            percentages.Add((decimal)usage.AlertsUsed / plan.MaxAlerts * 100);
        }

        if (plan.MaxSavedSearches > 0)
        {
            percentages.Add((decimal)usage.SavedSearchesUsed / plan.MaxSavedSearches * 100);
        }

        return percentages.Any() ? percentages.Max() : 0;
    }

    private async Task<decimal> CalculateRefundAmountAsync(int userId)
    {
        var subscription = await _lifecycle.GetUserSubscriptionAsync(userId);
        if (subscription == null) return 0m;

        var remainingDays = (subscription.CurrentPeriodEnd - DateTime.UtcNow).TotalDays;
        var totalDays = (subscription.CurrentPeriodEnd - subscription.CurrentPeriodStart).TotalDays;

        if (remainingDays <= 0) return 0m;

        var refundPercentage = (decimal)(remainingDays / totalDays);
        return subscription.Amount * refundPercentage;
    }
}
