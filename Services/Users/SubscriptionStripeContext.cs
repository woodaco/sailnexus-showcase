using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Subscription;
using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// Concrete <see cref="ISubscriptionStripeContext"/> — replaces the cross-partial
/// Stripe wiring that the old SubscriptionManagementService god-class kept on
/// itself (lazy <c>_lazyStripeSubscriptionService</c> et al, the
/// <c>_isStripeConfigured</c> flag, <c>EnsureStripeConfigured</c>,
/// <c>EnsureStripeInitializedAsync</c>, and the customer/price/product
/// upsert helpers). Scoped; every Stripe.net service is built over the
/// injected singleton <see cref="IStripeClient"/> (S01) — never over the
/// process-global <c>StripeConfiguration</c>, which nothing sets any more.
/// Lazy fields keep the original allocation profile.
///
/// The one-time product-initialisation latch (<c>_stripeProductsInitialized</c>)
/// is process-wide (static) to preserve identical behaviour to the original
/// god-class.
/// </summary>
public sealed class SubscriptionStripeContext : ISubscriptionStripeContext
{
    private readonly ILogger<SubscriptionStripeContext> _logger;
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cacheService;
    private readonly IStripeClient _stripeClient;

    private readonly string _stripeWebhookSecret;
    private readonly bool _isStripeConfigured;
    private readonly TimeSpan _cacheTimeout;

    // Stripe services — lazily initialised to avoid creating all 8 instances
    // per request when only one is exercised.
    private SubscriptionService? _lazySubscriptions;
    private CustomerService? _lazyCustomers;
    private ProductService? _lazyProducts;
    private PriceService? _lazyPrices;
    private InvoiceService? _lazyInvoices;
    private PaymentMethodService? _lazyPaymentMethods;
    private Stripe.Checkout.SessionService? _lazyCheckoutSessions;
    private Stripe.BillingPortal.SessionService? _lazyBillingPortalSessions;
    private SubscriptionScheduleService? _lazySubscriptionSchedules;

    // Process-wide one-time-initialisation latch for Stripe products / prices.
    // Preserves the original god-class behaviour byte-for-byte: products are
    // created at most once per process lifetime, gated by a semaphore.
    private static volatile bool _productsInitialized;
    private static readonly SemaphoreSlim _initLock = new(1, 1);

    public SubscriptionStripeContext(
        ILogger<SubscriptionStripeContext> logger,
        IConfiguration configuration,
        StripeApiSettings stripeSettings,
        IStripeClient stripeClient,
        SailboatNexusContext context,
        ICacheService cacheService)
    {
        _logger = logger;
        _context = context;
        _cacheService = cacheService;
        _stripeClient = stripeClient;

        _stripeWebhookSecret = stripeSettings.WebhookSecret;
        _isStripeConfigured = stripeSettings.IsBillingConfigured;
        _cacheTimeout = TimeSpan.FromMinutes(
            configuration.GetValue<int>("Subscription:CacheTimeoutMinutes", 15));

        if (!_isStripeConfigured)
        {
            _logger.LogWarning(
                "Stripe credentials not configured. Subscription features will return free-tier defaults. " +
                "Set Stripe:SecretKey, Stripe:WebhookSecret, and Stripe:PublishableKey to enable billing.");
        }
    }

    public bool IsStripeConfigured => _isStripeConfigured;
    public string StripeWebhookSecret => _stripeWebhookSecret;
    public TimeSpan CacheTimeout => _cacheTimeout;

    public SubscriptionService Subscriptions => _lazySubscriptions ??= new SubscriptionService(_stripeClient);
    public CustomerService Customers => _lazyCustomers ??= new CustomerService(_stripeClient);
    public ProductService Products => _lazyProducts ??= new ProductService(_stripeClient);
    public PriceService Prices => _lazyPrices ??= new PriceService(_stripeClient);
    public InvoiceService Invoices => _lazyInvoices ??= new InvoiceService(_stripeClient);
    public PaymentMethodService PaymentMethods => _lazyPaymentMethods ??= new PaymentMethodService(_stripeClient);
    public Stripe.Checkout.SessionService CheckoutSessions =>
        _lazyCheckoutSessions ??= new Stripe.Checkout.SessionService(_stripeClient);
    public Stripe.BillingPortal.SessionService BillingPortalSessions =>
        _lazyBillingPortalSessions ??= new Stripe.BillingPortal.SessionService(_stripeClient);

    public SubscriptionScheduleService SubscriptionSchedules =>
        _lazySubscriptionSchedules ??= new SubscriptionScheduleService(_stripeClient);

    public void EnsureConfigured()
    {
        if (!_isStripeConfigured)
        {
            // S06 (FIND-107): a typed exception the controllers map to 503 BILLING_UNAVAILABLE.
            throw new BillingUnavailableException();
        }
    }

    /// <summary>
    /// Retries a Stripe SDK call on transient failures (5xx, network errors, Stripe
    /// transient error codes) with exponential back-off.  The Stripe SDK already
    /// retries 429 / rate-limit errors, so this covers the gaps: server errors,
    /// timeouts, connection drops, and Stripe error codes that indicate a temporary
    /// backend issue.
    /// </summary>
    internal async Task<T> RetryAsync<T>(string operationName, Func<Task<T>> call, int maxRetries = 3)
    {
        var delay = TimeSpan.FromSeconds(1);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await call();
            }
            catch (StripeException ex) when (IsRetryableStripeError(ex.StripeError) && attempt < maxRetries)
            {
                _logger.LogWarning(
                    "Stripe {Operation} transient error (attempt {Attempt}/{Max}): {Code} {Message}",
                    operationName, attempt + 1, ex.StripeError?.Code, ex.StripeError?.Message);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch (HttpRequestException ex) when (attempt < maxRetries)
            {
                _logger.LogWarning(
                    "Stripe {Operation} network error (attempt {Attempt}/{Max}): {Message}",
                    operationName, attempt + 1, ex.Message);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch (TaskCanceledException ex) when (attempt < maxRetries
                && (ex.InnerException is TimeoutException || ex.InnerException is HttpRequestException))
            {
                _logger.LogWarning(
                    "Stripe {Operation} timeout (attempt {Attempt}/{Max}): {Message}",
                    operationName, attempt + 1, ex.Message);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch (TimeoutException) when (attempt < maxRetries)
            {
                _logger.LogWarning(
                    "Stripe {Operation} timeout (attempt {Attempt}/{Max})",
                    operationName, attempt + 1);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch (IOException) when (attempt < maxRetries)
            {
                _logger.LogWarning(
                    "Stripe {Operation} I/O error (attempt {Attempt}/{Max})",
                    operationName, attempt + 1);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch (ObjectDisposedException) when (attempt < maxRetries)
            {
                _logger.LogWarning(
                    "Stripe {Operation} disposed (attempt {Attempt}/{Max})",
                    operationName, attempt + 1);
                await Task.Delay(delay);
                delay = TimeSpan.FromMilliseconds(delay.TotalMilliseconds * 2 + Random.Shared.Next(0, 500));
            }
            catch
            {
                throw;
            }
        }
    }

    private static bool IsRetryableStripeError(StripeError? error) =>
        error != null &&
        (error.Code is "rate_limit" or "idempotency_error" or "api_error"
            or "timeout" or "connection_error" or "try_again_later"
            or null);

    public async Task EnsureInitializedAsync()
    {
        if (_productsInitialized || !_isStripeConfigured)
        {
            return;
        }

        await _initLock.WaitAsync();
        try
        {
            if (!_productsInitialized)
            {
                await InitializeStripeProductsAsync();
                _productsInitialized = true;
            }
        }
        finally
        {
            _initLock.Release();
        }
    }

    public async Task<Customer> GetOrCreateStripeCustomerAsync(Models.User user)
    {
        // Reuse the customer of the user's newest Source=Stripe row. An admin
        // grant's synthetic admin_… customer id is not a Stripe customer: looking
        // it up throws and would mint a duplicate customer on every checkout.
        var existingSubscription = await _context.UserSubscriptions
            .Where(s => s.UserId == user.Id)
            .StripeCustomerRows()
            .FirstOrDefaultAsync();

        if (existingSubscription != null)
        {
            try
            {
                return await RetryAsync("Customers.GetAsync", () => Customers.GetAsync(existingSubscription.StripeCustomerId));
            }
            catch (StripeException)
            {
                // Customer doesn't exist in Stripe anymore — fall through to create.
            }
        }

        var customerOptions = new CustomerCreateOptions
        {
            Email = user.Email,
            Name = $"{user.FirstName} {user.LastName}".Trim(),
            Metadata = new Dictionary<string, string>
            {
                ["user_id"] = user.Id.ToString(),
                ["created_via"] = "api"
            }
        };

        return await RetryAsync("Customers.CreateAsync", () => Customers.CreateAsync(customerOptions));
    }

    public async Task<string?> GetStripePriceIdAsync(string planId, string interval = BillingInterval.Month)
    {
        // S05 (FIND-082): the price is matched on interval AND the catalog amount for that
        // interval. The old lookup took the first "month" price of the product, so annual was
        // unreachable and a price left over from an earlier catalog amount could be charged.
        if (!SubscriptionPlanCatalog.PredefinedPlans.TryGetValue(planId, out var plan)
            || plan.UnitAmountFor(interval) is not { } unitAmount)
        {
            return null;
        }

        var cacheKey = $"stripe_price:{planId}:{interval}";
        var cachedPriceId = await _cacheService.GetAsync<string>(cacheKey);
        if (!string.IsNullOrEmpty(cachedPriceId))
        {
            return cachedPriceId;
        }

        var product = await FindCatalogProductAsync(planId);
        if (product == null)
        {
            return null;
        }

        var prices = await GetStripePricesForProductAsync(product.Id);
        var price = MatchCatalogPrice(prices, plan, interval, unitAmount);

        if (price != null)
        {
            await _cacheService.SetAsync(cacheKey, price.Id, _cacheTimeout);
        }
        else
        {
            _logger.LogWarning(
                "No active Stripe price for plan {PlanId} at {UnitAmount} {Currency} per {Interval} on product {ProductId}",
                planId, unitAmount, plan.Currency, interval, product.Id);
        }

        return price?.Id;
    }

    /// <summary>
    /// S05 (FIND-082): the product's active recurring price that is exactly the catalog's
    /// price for <paramref name="interval"/> — same interval (every 1), amount and currency.
    /// </summary>
    internal static Price? MatchCatalogPrice(
        IEnumerable<Price> prices, SubscriptionPlanConfiguration plan, string interval, long unitAmount) =>
        prices.FirstOrDefault(p =>
            p.Active
            && p.Recurring?.Interval == interval
            && (p.Recurring.IntervalCount is 0 or 1)
            && p.UnitAmount == unitAmount
            && string.Equals(p.Currency, plan.Currency, StringComparison.OrdinalIgnoreCase));

    private async Task<Product?> FindCatalogProductAsync(string planId)
    {
        var products = await RetryAsync("Products.ListAsync", () => Products.ListAsync(new ProductListOptions
        {
            Active = true,
            Limit = 100
        }));

        return products.FirstOrDefault(p =>
            p.Metadata.ContainsKey("plan_id") && p.Metadata["plan_id"] == planId);
    }

    public async Task<string?> ResolvePlanIdForPriceAsync(string priceId, string? productId)
    {
        var cacheKey = $"stripe_price_plan:{priceId}";
        var cached = await _cacheService.GetAsync<string>(cacheKey);
        if (!string.IsNullOrEmpty(cached) && SubscriptionPlanCatalog.PredefinedPlans.ContainsKey(cached))
        {
            return cached;
        }

        string? planId;
        try
        {
            if (string.IsNullOrEmpty(productId))
            {
                var price = await RetryAsync("Prices.GetAsync", () => Prices.GetAsync(priceId));
                planId = SubscriptionPlanCatalog.PlanIdFromMetadata(price.Metadata);
                productId = price.ProductId;
            }
            else
            {
                planId = null;
            }

            if (planId == null && !string.IsNullOrEmpty(productId))
            {
                var product = await RetryAsync("Products.GetAsync", () => Products.GetAsync(productId));
                planId = SubscriptionPlanCatalog.PlanIdFromMetadata(product.Metadata);
            }
        }
        catch (StripeException ex) when (ex.StripeError?.Code == "resource_missing")
        {
            return null;
        }

        if (planId != null)
        {
            await _cacheService.SetAsync(cacheKey, planId, _cacheTimeout);
        }

        return planId;
    }

    private async Task<IList<Price>> GetStripePricesForProductAsync(string? productId)
    {
        if (string.IsNullOrEmpty(productId))
        {
            return new List<Price>();
        }

        var prices = await RetryAsync("Prices.ListAsync", () => Prices.ListAsync(new PriceListOptions
        {
            Product = productId,
            Active = true,
            Limit = 100
        }));

        return prices.ToList();
    }

    private async Task InitializeStripeProductsAsync()
    {
        if (!_isStripeConfigured) return;

        try
        {
            // S06 (FIND-104): only plans a subscription can be on become Stripe products.
            foreach (var planConfig in SubscriptionPlanCatalog.StripeBackedPlans)
            {
                await EnsureStripeProductExists(planConfig);
            }

            _logger.LogInformation("Stripe products initialization completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error initializing Stripe products");
        }
    }

    /// <summary>
    /// Upserts the plan's Stripe product and one recurring price per interval the catalog
    /// sells it on (S05, FIND-082: monthly and, for paid plans, annual). Internal so the
    /// upsert is testable without the process-wide initialisation latch.
    /// </summary>
    internal async Task EnsureStripeProductExists(SubscriptionPlanConfiguration planConfig)
    {
        try
        {
            var existingProduct = await FindCatalogProductAsync(planConfig.Id);

            if (existingProduct == null)
            {
                var productOptions = new ProductCreateOptions
                {
                    Name = planConfig.Name,
                    Description = planConfig.Description,
                    Metadata = new Dictionary<string, string>
                    {
                        ["plan_id"] = planConfig.Id
                    }
                };

                existingProduct = await RetryAsync("Products.CreateAsync", () => Products.CreateAsync(productOptions));
            }

            var prices = await GetStripePricesForProductAsync(existingProduct.Id);
            foreach (var interval in planConfig.Intervals)
            {
                var unitAmount = planConfig.UnitAmountFor(interval)!.Value;
                if (MatchCatalogPrice(prices, planConfig, interval, unitAmount) != null)
                {
                    continue;
                }

                var priceOptions = new PriceCreateOptions
                {
                    Product = existingProduct.Id,
                    UnitAmount = unitAmount, // cents
                    Currency = planConfig.Currency.ToLower(),
                    Recurring = new PriceRecurringOptions
                    {
                        Interval = interval
                    },
                    Metadata = new Dictionary<string, string>
                    {
                        ["plan_id"] = planConfig.Id,
                        ["interval"] = interval
                    }
                };

                await RetryAsync("Prices.CreateAsync", () => Prices.CreateAsync(priceOptions));
                _logger.LogInformation(
                    "Created Stripe price for plan {PlanId}: {UnitAmount} {Currency} per {Interval}",
                    planConfig.Id, unitAmount, planConfig.Currency, interval);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error ensuring Stripe product exists for plan {PlanId}", planConfig.Id);
        }
    }
}
