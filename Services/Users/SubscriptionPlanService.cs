using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Monitoring;
using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// Concrete <see cref="ISubscriptionPlanService"/> — preserves the exact two-call
/// parallel Stripe-fetch + product/price grouping the god-class did, and the
/// fallback-to-predefined-plans behaviour when Stripe is unconfigured or
/// errors. Pure read path; no DB writes.
/// </summary>
public sealed class SubscriptionPlanService : ISubscriptionPlanService
{
    private readonly ILogger<SubscriptionPlanService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly ICacheService _cacheService;
    private readonly IMetricsService _metricsService;
    private readonly ISubscriptionStripeContext _stripe;

    public SubscriptionPlanService(
        ILogger<SubscriptionPlanService> logger,
        IStructuredLoggingService structuredLogging,
        ICacheService cacheService,
        IMetricsService metricsService,
        ISubscriptionStripeContext stripe)
    {
        _logger = logger;
        _structuredLogging = structuredLogging;
        _cacheService = cacheService;
        _metricsService = metricsService;
        _stripe = stripe;
    }

    public async Task<List<SubscriptionPlanDto>> GetAvailablePlansAsync()
    {
        const string cacheKey = "subscription_plans";

        try
        {
            // If Stripe is not configured, return predefined plans without Stripe data
            if (!_stripe.IsStripeConfigured)
            {
                return SubscriptionPlanCatalog.PredefinedPlans.Values.OrderBy(p => p.SortOrder)
                    .Select(config => SubscriptionPlanCatalog.MapPlanConfigToDto(config))
                    .ToList();
            }

            var cachedPlans = await _cacheService.GetAsync<List<SubscriptionPlanDto>>(cacheKey);
            if (cachedPlans != null)
            {
                return cachedPlans;
            }

            await _stripe.EnsureInitializedAsync();

            var correlationId = _structuredLogging.GetCurrentCorrelationId();
            _structuredLogging.LogBusinessOperation("GetAvailablePlans", "SubscriptionPlanService",
                LogLevel.Information, "Fetching available subscription plans from Stripe", correlationId: correlationId);

            // Fetch products and prices in parallel — two API calls total, not N+1.
            var productsTask = _stripe.Products.ListAsync(new ProductListOptions
            {
                Active = true,
                Limit = 100
            });
            var pricesTask = _stripe.Prices.ListAsync(new PriceListOptions
            {
                Active = true,
                Limit = 100
            });
            await Task.WhenAll(productsTask, pricesTask).ConfigureAwait(false);

            var stripeProducts = await productsTask.ConfigureAwait(false);
            var allStripePrices = await pricesTask.ConfigureAwait(false);

            var productLookup = stripeProducts
                .Where(p => p.Metadata.ContainsKey("plan_id"))
                .ToDictionary(p => p.Metadata["plan_id"], p => p);

            var pricesByProduct = allStripePrices
                .Where(p => !string.IsNullOrEmpty(p.ProductId))
                .GroupBy(p => p.ProductId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var orderedConfigs = SubscriptionPlanCatalog.PredefinedPlans.Values
                .OrderBy(p => p.SortOrder)
                .ToList();
            var plans = new List<SubscriptionPlanDto>();
            foreach (var config in orderedConfigs)
            {
                productLookup.TryGetValue(config.Id, out var stripeProduct);
                var priceId = (stripeProduct is not null
                    && pricesByProduct.TryGetValue(stripeProduct.Id, out var productPrices))
                    ? productPrices.FirstOrDefault()?.Id
                    : null;

                plans.Add(SubscriptionPlanCatalog.MapPlanConfigToDto(
                    config,
                    stripeProductId: stripeProduct?.Id,
                    stripePriceId: priceId));
            }

            await _cacheService.SetAsync(cacheKey, plans, _stripe.CacheTimeout);

            await _metricsService.IncrementCounterAsync("subscription_plans_fetched");

            return plans;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_plans_errors");
            _structuredLogging.LogError(ex, "GetAvailablePlans", "SubscriptionPlanService",
                "Error fetching subscription plans");

            return SubscriptionPlanCatalog.PredefinedPlans.Values.OrderBy(p => p.SortOrder)
                .Select(config => SubscriptionPlanCatalog.MapPlanConfigToDto(config))
                .ToList();
        }
    }

    public List<string> GetPlanFeatures(string planId)
    {
        if (SubscriptionPlanCatalog.ResolveEntitlementPlan(planId) is { } config)
        {
            return config.Features.ToList();
        }

        return SubscriptionPlanCatalog.PredefinedPlans["free"].Features.ToList();
    }
}
