namespace SailNexus.Services.Users;

/// <summary>
/// S06 (FIND-107): whether subscription billing can run in this process. Missing Stripe
/// credentials are a degraded state, not a startup or constructor failure: the plan catalog,
/// subscription status and usage still answer, and billing actions answer
/// <c>503 BILLING_UNAVAILABLE</c> (<see cref="Filters.RequiresBillingAttribute"/>).
/// </summary>
public interface IBillingAvailability
{
    /// <summary>True when every credential billing needs is configured.</summary>
    bool IsAvailable { get; }

    /// <summary><c>live</c>, <c>test</c> or <c>disabled</c>.</summary>
    string Mode { get; }
}

/// <summary>
/// <see cref="IBillingAvailability"/> over the one resolved <see cref="StripeApiSettings"/> — the
/// same <see cref="StripeApiSettings.IsBillingConfigured"/> rule
/// <see cref="SubscriptionStripeContext"/> gates on, so the filter and the services never disagree.
/// </summary>
public sealed class BillingAvailability : IBillingAvailability
{
    private readonly StripeApiSettings _settings;

    public BillingAvailability(StripeApiSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public bool IsAvailable => _settings.IsBillingConfigured;

    public string Mode => IsAvailable ? _settings.Mode : "disabled";
}
