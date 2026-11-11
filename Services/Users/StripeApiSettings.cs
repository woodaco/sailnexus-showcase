namespace SailNexus.Services.Users;

/// <summary>
/// The one resolved view of the Stripe credentials (REFACTOR_PLAN S01).
///
/// Before S01 two classes resolved the secret key with different precedence
/// rules and each wrote the result into the process-global
/// <c>StripeConfiguration.ApiKey</c> from its constructor, so the key the SDK
/// used depended on which scoped service happened to be constructed last.
/// Now the key is resolved once, here, and the singleton
/// <see cref="Stripe.IStripeClient"/> built by
/// <see cref="Extensions.StripeServiceCollectionExtensions.AddStripeClient"/>
/// carries it. Nothing writes the global configuration any more.
///
/// Secret-key precedence (unchanged from <see cref="PaymentService"/>, the
/// documented rule in docs/BILLING.md):
/// <list type="number">
///   <item>the environment-specific key — <c>Stripe:TestSecretKey</c> in
///   Development, <c>Stripe:LiveSecretKey</c> elsewhere;</item>
///   <item>the generic <c>Stripe:SecretKey</c>;</item>
///   <item>the <c>STRIPE_SECRET_KEY</c> environment variable.</item>
/// </list>
/// Empty strings count as missing at every step.
/// </summary>
public sealed class StripeApiSettings
{
    public StripeApiSettings(string? secretKey, string? publishableKey = null, string? webhookSecret = null)
    {
        SecretKey = string.IsNullOrWhiteSpace(secretKey) ? null : secretKey.Trim();
        PublishableKey = publishableKey ?? string.Empty;
        WebhookSecret = webhookSecret ?? string.Empty;
    }

    /// <summary>The resolved secret API key, or <c>null</c> when none is configured.</summary>
    public string? SecretKey { get; }

    /// <summary><c>Stripe:PublishableKey</c>, or empty.</summary>
    public string PublishableKey { get; }

    /// <summary><c>Stripe:WebhookSecret</c>, or empty.</summary>
    public string WebhookSecret { get; }

    /// <summary>True when a secret key is present, so outbound Stripe calls can authenticate.</summary>
    public bool HasSecretKey => SecretKey is not null;

    /// <summary>
    /// True when every credential subscription billing needs is present: the
    /// secret key for API calls, the webhook secret for signed deliveries and
    /// the publishable key the SPA hands to Stripe.js.
    /// </summary>
    public bool IsBillingConfigured =>
        HasSecretKey && WebhookSecret.Length > 0 && PublishableKey.Length > 0;

    /// <summary><c>live</c>, <c>test</c> or <c>disabled</c>, derived from the secret key prefix.</summary>
    public string Mode => SecretKey switch
    {
        null => "disabled",
        var key when key.StartsWith("sk_live_", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("rk_live_", StringComparison.OrdinalIgnoreCase) => "live",
        _ => "test",
    };

    public static StripeApiSettings FromConfiguration(IConfiguration configuration, IHostEnvironment environment) =>
        new(
            ResolveSecretKey(configuration, environment.IsDevelopment()),
            configuration["Stripe:PublishableKey"],
            configuration["Stripe:WebhookSecret"]);

    public static string? ResolveSecretKey(IConfiguration configuration, bool isDevelopment)
    {
        var envSpecificKey = isDevelopment
            ? configuration["Stripe:TestSecretKey"]
            : configuration["Stripe:LiveSecretKey"];
        if (!string.IsNullOrWhiteSpace(envSpecificKey))
        {
            return envSpecificKey;
        }

        var genericKey = configuration["Stripe:SecretKey"];
        if (!string.IsNullOrWhiteSpace(genericKey))
        {
            return genericKey;
        }

        var envVar = Environment.GetEnvironmentVariable("STRIPE_SECRET_KEY");
        return string.IsNullOrWhiteSpace(envVar) ? null : envVar;
    }
}
