using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;
using Stripe;

namespace SailNexus.Services.Users;

public class PaymentService : IPaymentService
{
    private readonly SailboatNexusContext _context;
    private readonly IConfiguration _configuration;
    private readonly ILogger<PaymentService> _logger;
    private readonly CustomerService _stripeCustomerService;
    private readonly PaymentIntentService _stripePaymentIntentService;
    private readonly RefundService _stripeRefundService;
    private readonly string _stripeWebhookSecret;
    private readonly bool _hasSecretKey;

    public PaymentService(
        SailboatNexusContext context,
        IConfiguration configuration,
        ILogger<PaymentService> logger,
        IWebHostEnvironment environment,
        IStripeClient stripeClient)
    {
        _context = context;
        _configuration = configuration;
        _logger = logger;

        // S01: every Stripe.net service is built over the injected singleton
        // client (see StripeServiceCollectionExtensions). The key it carries is
        // resolved by the same StripeApiSettings rule used here to validate it.
        _stripeCustomerService = new CustomerService(stripeClient);
        _stripePaymentIntentService = new PaymentIntentService(stripeClient);
        _stripeRefundService = new RefundService(stripeClient);

        var stripeApiKey = StripeApiSettings.ResolveSecretKey(configuration, environment.IsDevelopment());

        if (string.IsNullOrEmpty(stripeApiKey))
        {
            // S06 (FIND-107): a missing key is a degraded state, not a construction failure.
            // Throwing here used to 500 every action of every controller that takes this
            // service — SubscriptionController's anonymous /plans included — in Development and
            // Production. Now the catalog, status and usage keep answering; the Stripe-calling
            // methods below throw BillingUnavailableException (503 BILLING_UNAVAILABLE). Production still logs it
            // as an error: a live deployment without Stripe is a misconfiguration to fix.
            if (environment.IsAnyTestEnvironment())
            {
                _logger.LogWarning(
                    "Stripe API key not configured in {Environment} environment. Billing is unavailable; " +
                    "payment-modifying calls answer BILLING_UNAVAILABLE.",
                    environment.EnvironmentName);
            }
            else
            {
                _logger.LogError(environment.IsDevelopment()
                    ? "Stripe API key not configured. Set 'Stripe:SecretKey' or 'Stripe:TestSecretKey' in configuration (appsettings.Development.json or user secrets). Billing is unavailable until it is."
                    : "CRITICAL: Stripe API key not configured for production. Billing is unavailable: payment actions answer 503 BILLING_UNAVAILABLE.");
            }

            _hasSecretKey = false;
            _stripeWebhookSecret = string.Empty;
            return;
        }

        _hasSecretKey = true;

        // Validate API key format
        var expectedPrefix = environment.IsDevelopment() ? "sk_test_" : "sk_live_";
        if (!stripeApiKey.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var keyType = stripeApiKey.StartsWith("sk_live_", StringComparison.OrdinalIgnoreCase) ? "production" : "test";
            var envType = environment.IsDevelopment() ? "development" : "production";
            _logger.LogInformation(
                "Stripe API key mismatch: Using {KeyType} key in {EnvType} environment. " +
                "Switch to a live key before accepting real payments.",
                keyType, envType);
        }

        _stripeWebhookSecret = GetStripeWebhookSecret(environment.IsDevelopment());

        if (string.IsNullOrEmpty(_stripeWebhookSecret))
        {
            _logger.LogWarning("Stripe webhook secret not configured. Webhook signature verification will fail.");
        }

        _logger.LogInformation(
            "Payment service initialized for {Environment} environment with {KeyType} Stripe key",
            environment.IsDevelopment() ? "Development" : "Production",
            stripeApiKey.StartsWith("sk_live_") ? "live" : "test");
    }

    /// <summary>S06 (FIND-107): the guard every Stripe-calling method runs first.</summary>
    private void EnsureStripeAvailable()
    {
        if (!_hasSecretKey)
        {
            throw new BillingUnavailableException();
        }
    }

    private string GetStripeWebhookSecret(bool isDevelopment)
    {
        var envSpecificSecret = isDevelopment
            ? _configuration["Stripe:TestWebhookSecret"]
            : _configuration["Stripe:LiveWebhookSecret"];

        if (!string.IsNullOrEmpty(envSpecificSecret))
            return envSpecificSecret;

        var genericSecret = _configuration["Stripe:WebhookSecret"];
        if (!string.IsNullOrEmpty(genericSecret))
            return genericSecret;

        // Fall back to environment variable
        return Environment.GetEnvironmentVariable("STRIPE_WEBHOOK_SECRET") ?? "";
    }

    // S09 (FIND-102, FIND-022): the card CRUD (create/update/list/delete payment method,
    // SetupIntent, payment-method validation) is gone. Cards are managed on the Stripe-hosted
    // Customer Portal (POST /api/billing/portal-session); the app never handles card data.

    public async Task<PaymentResultDto> ProcessPaymentAsync(string userId, decimal amount, string currency, string description)
    {
        EnsureStripeAvailable();

        try
        {
            _logger.LogInformation("Processing payment of {Amount} {Currency} for user {UserId}", amount, currency, userId);

            var stripeCustomerId = await GetOrCreateStripeCustomerAsync(userId);

            // Create payment intent (outside transaction - external API call shouldn't be retried)
            var options = new PaymentIntentCreateOptions
            {
                Amount = (long)Math.Round(amount * 100, MidpointRounding.AwayFromZero), // Convert to cents with proper rounding
                Currency = currency.ToLower(),
                Customer = stripeCustomerId,
                Description = description,
                AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
                {
                    Enabled = true
                }
            };

            var paymentIntent = await _stripePaymentIntentService.CreateAsync(options);

            // Store payment record - use execution strategy for SQL Server retry support
            var payment = new PaymentRecord
            {
                UserId = userId,
                StripePaymentIntentId = paymentIntent.Id,
                Amount = amount,
                Currency = currency,
                Status = paymentIntent.Status,
                Description = description,
                CreatedAt = DateTime.UtcNow
            };

            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    _context.PaymentRecords.Add(payment);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            return new PaymentResultDto
            {
                Success = paymentIntent.Status == "succeeded",
                PaymentIntentId = paymentIntent.Id,
                ClientSecret = paymentIntent.ClientSecret,
                Status = paymentIntent.Status,
                Amount = amount,
                Currency = currency
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe error processing payment for user {UserId}", userId);
            return new PaymentResultDto
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing payment for user {UserId}", userId);
            throw;
        }
    }

    public async Task<PaymentResultDto> ProcessSubscriptionPaymentAsync(string userId, string subscriptionId, decimal amount)
    {
        // This is typically handled automatically by Stripe subscriptions
        // But we can use it for one-time charges related to subscriptions
        return await ProcessPaymentAsync(userId, amount, "usd", $"Subscription payment for {subscriptionId}");
    }

    public async Task ProcessWebhookAsync(PaymentWebhookDto webhook)
    {
        try
        {
            _logger.LogInformation("Processing payment webhook: {EventType}", webhook.Type);

            // SECURITY: When webhook secret is configured, signature verification is REQUIRED
            if (!string.IsNullOrEmpty(_stripeWebhookSecret))
            {
                // Signature is required when webhook secret is configured
                if (string.IsNullOrEmpty(webhook.Signature))
                {
                    _logger.LogWarning(
                        "SECURITY: Webhook received without signature when secret is configured. " +
                        "Rejecting potentially spoofed webhook of type {EventType}",
                        webhook.Type);
                    throw new UnauthorizedAccessException("Webhook signature is required but was not provided");
                }

                try
                {
                    var stripeEvent = EventUtility.ConstructEvent(
                        webhook.RawBody,
                        webhook.Signature,
                        _stripeWebhookSecret
                    );
                    webhook.Type = stripeEvent.Type;
                    // Store the original Stripe object for processing
                    webhook.Data["stripe_object"] = stripeEvent.Data.Object;
                }
                catch (StripeException ex)
                {
                    _logger.LogError(ex, "SECURITY: Invalid webhook signature detected");
                    throw new UnauthorizedAccessException("Invalid webhook signature");
                }
            }
            else
            {
                // No webhook secret configured - log warning but allow processing (dev/test only)
                _logger.LogWarning(
                    "SECURITY WARNING: Processing webhook without signature verification. " +
                    "Configure Stripe:WebhookSecret in production environments. EventType: {EventType}",
                    webhook.Type);
            }

            var stripeObject = webhook.Data.ContainsKey("stripe_object") ? webhook.Data["stripe_object"] : null;

            switch (webhook.Type)
            {
                case StripeEventTypes.PaymentIntentSucceeded:
                    await HandlePaymentSucceededAsync(stripeObject as PaymentIntent);
                    break;

                case StripeEventTypes.PaymentIntentPaymentFailed:
                    await HandlePaymentFailedAsync(stripeObject as PaymentIntent);
                    break;

                case StripeEventTypes.ChargeRefunded:
                    await HandleRefundAsync(stripeObject as Charge);
                    break;

                case StripeEventTypes.CustomerSubscriptionCreated:
                case StripeEventTypes.CustomerSubscriptionUpdated:
                case StripeEventTypes.CustomerSubscriptionDeleted:
                    // These are handled by SubscriptionService
                    _logger.LogInformation("Subscription webhook received: {Type}", webhook.Type);
                    break;

                default:
                    _logger.LogDebug("Unhandled webhook type: {Type}", webhook.Type);
                    break;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing payment webhook");
            throw;
        }
    }

    public async Task<RefundResultDto> ProcessRefundAsync(string paymentIntentId, decimal? amount = null, string? reason = null)
    {
        EnsureStripeAvailable();

        try
        {
            _logger.LogInformation("Processing refund for payment intent {PaymentIntentId}", paymentIntentId);

            var options = new RefundCreateOptions
            {
                PaymentIntent = paymentIntentId,
                Reason = reason ?? "requested_by_customer"
            };

            if (amount.HasValue)
            {
                options.Amount = (long)Math.Round(amount.Value * 100, MidpointRounding.AwayFromZero); // Convert to cents with proper rounding
            }

            var refund = await _stripeRefundService.CreateAsync(options);

            var payment = await _context.PaymentRecords
                .FirstOrDefaultAsync(p => p.StripePaymentIntentId == paymentIntentId);

            if (payment != null)
            {
                payment.RefundedAmount = (payment.RefundedAmount ?? 0) + (amount ?? payment.Amount);
                payment.RefundStatus = refund.Status;
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            return new RefundResultDto
            {
                Success = refund.Status == "succeeded",
                RefundId = refund.Id,
                Amount = refund.Amount / 100m, // Convert from cents
                Status = refund.Status,
                Reason = refund.Reason
            };
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Error processing refund for payment intent {PaymentIntentId}", paymentIntentId);
            return new RefundResultDto
            {
                Success = false,
                ErrorMessage = ex.Message
            };
        }
    }

    /// <summary>
    /// S09 (FIND-102): <paramref name="aspNetUserId"/> is the Identity user id (a GUID) — what
    /// every controller passes. It used to be int.TryParse'd as the domain <c>User.Id</c>, so
    /// every real caller failed with "Invalid user ID format". The customer comes from the
    /// user's own Stripe-backed subscription rows (the customer Stripe is already billing),
    /// then the legacy <c>User.StripeCustomerId</c>; only a user with neither gets a new one.
    /// </summary>
    private async Task<string> GetOrCreateStripeCustomerAsync(string aspNetUserId)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId);
        if (user == null)
        {
            throw new ArgumentException($"User {aspNetUserId} not found", nameof(aspNetUserId));
        }

        var subscriptionCustomerId = await _context.UserSubscriptions
            .Where(s => s.AspNetUserId == aspNetUserId)
            .StripeCustomerRows()
            .Select(s => s.StripeCustomerId)
            .FirstOrDefaultAsync();
        if (!string.IsNullOrEmpty(subscriptionCustomerId))
        {
            return subscriptionCustomerId;
        }

        if (!string.IsNullOrEmpty(user.StripeCustomerId))
        {
            return user.StripeCustomerId;
        }

        // Create new Stripe customer (outside transaction - external API call shouldn't be retried)
        var options = new CustomerCreateOptions
        {
            Email = user.Email,
            Name = $"{user.FirstName} {user.LastName}",
            Metadata = new Dictionary<string, string>
            {
                { "UserId", user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) },
                { "AspNetUserId", aspNetUserId }
            }
        };

        var customer = await _stripeCustomerService.CreateAsync(options);

        // Save customer ID to database - use execution strategy for SQL Server retry support
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                user.StripeCustomerId = customer.Id;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        });

        return customer.Id;
    }

    private async Task HandlePaymentSucceededAsync(PaymentIntent? paymentIntent)
    {
        if (paymentIntent == null) return;

        var payment = await _context.PaymentRecords
            .FirstOrDefaultAsync(p => p.StripePaymentIntentId == paymentIntent.Id);

        if (payment == null) return;

        // Use execution strategy to wrap transaction for SQL Server retry support
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                payment.Status = "succeeded";
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        });
    }

    private async Task HandlePaymentFailedAsync(PaymentIntent? paymentIntent)
    {
        if (paymentIntent == null) return;

        var payment = await _context.PaymentRecords
            .FirstOrDefaultAsync(p => p.StripePaymentIntentId == paymentIntent.Id);

        if (payment == null) return;

        // Use execution strategy to wrap transaction for SQL Server retry support
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                payment.Status = "failed";
                payment.FailureMessage = paymentIntent.LastPaymentError?.Message;
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        });
    }

    private async Task HandleRefundAsync(Charge? charge)
    {
        if (charge == null) return;

        var payment = await _context.PaymentRecords
            .FirstOrDefaultAsync(p => p.StripePaymentIntentId == charge.PaymentIntentId);

        if (payment == null) return;

        // Use execution strategy to wrap transaction for SQL Server retry support
        var strategy = _context.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                payment.RefundedAmount = charge.AmountRefunded / 100m; // Convert from cents
                payment.RefundStatus = charge.Refunded ? "refunded" : "partial_refund";
                payment.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        });
    }
}
