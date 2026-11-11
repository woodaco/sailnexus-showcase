using Microsoft.Extensions.DependencyInjection.Extensions;
using SailNexus.Services.Users;
using Stripe;

namespace SailNexus.Extensions;

/// <summary>
/// Registers the one Stripe client the application talks to Stripe through
/// (REFACTOR_PLAN S01, BAR B0/X7).
///
/// <see cref="StripeClient"/> is thread-safe and holds a pooled
/// <see cref="HttpClient"/>, so it is a singleton. Every Stripe.net service is
/// constructed over it as <c>new XService(stripeClient)</c>; a parameterless
/// <c>new XService()</c> would fall back to the process-global
/// <c>StripeConfiguration</c>, which nothing configures any more, and
/// <c>StripeSeamScanTests</c> fails the build if one appears.
///
/// Tests swap the client for one built over a fake
/// <see cref="HttpMessageHandler"/> (Tests/Unit/Billing/Stripe), so the whole
/// billing stack runs against recorded Stripe JSON with no network.
/// </summary>
public static class StripeServiceCollectionExtensions
{
    public static IServiceCollection AddStripeClient(this IServiceCollection services)
    {
        services.TryAddSingleton(sp => StripeApiSettings.FromConfiguration(
            sp.GetRequiredService<IConfiguration>(),
            sp.GetRequiredService<IHostEnvironment>()));

        services.TryAddSingleton<IStripeClient>(sp =>
            StripeClientFactory.Create(sp.GetRequiredService<StripeApiSettings>()));

        // S06 (FIND-107): missing credentials degrade billing (503 BILLING_UNAVAILABLE on
        // billing actions) instead of failing construction. Resolved per call from the
        // current StripeApiSettings registration, so a test host that swaps the settings
        // (UseStripeSimulator) swaps availability with them.
        services.TryAddSingleton<IBillingAvailability>(sp =>
            new BillingAvailability(sp.GetRequiredService<StripeApiSettings>()));

        return services;
    }
}

/// <summary>
/// Builds a <see cref="StripeClient"/> from resolved settings. Production
/// passes no handler and gets Stripe.net's default pooled
/// <see cref="HttpClient"/>; tests pass a fake handler so the exact
/// production construction path is what runs under test.
/// </summary>
public static class StripeClientFactory
{
    public static IStripeClient Create(
        StripeApiSettings settings,
        HttpMessageHandler? handler = null,
        int? maxNetworkRetries = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var httpClient = handler is null
            ? SystemNetHttpClient.BuildDefaultSystemNetHttpClient()
            : new HttpClient(handler, disposeHandler: false) { Timeout = SystemNetHttpClient.DefaultHttpTimeout };

        var stripeHttpClient = new SystemNetHttpClient(
            httpClient,
            maxNetworkRetries ?? StripeConfiguration.MaxNetworkRetries);

        // A null key is legal: the client builds, and any call made through
        // it fails with Stripe's own "no API key" error. Callers gate on
        // StripeApiSettings.HasSecretKey / IsBillingConfigured first.
        return new StripeClient(new StripeClientOptions
        {
            ApiKey = settings.SecretKey,
            HttpClient = stripeHttpClient,
        });
    }
}
