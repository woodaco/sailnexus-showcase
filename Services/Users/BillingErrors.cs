namespace SailNexus.Services.Users;

/// <summary>
/// S06 (FIND-104): the plan a checkout or subscribe asked for cannot be bought — an unknown id,
/// the Free plan, or an internal fixture plan (<see cref="Testing.E2EFixturePlans"/>). Thrown
/// before any Stripe call; controllers answer <c>400 PLAN_NOT_PURCHASABLE</c>.
/// An <see cref="ArgumentException"/>, so callers that already mapped invalid input to 400 keep doing so.
/// </summary>
public sealed class PlanNotPurchasableException : ArgumentException
{
    public const string ErrorCode = "PLAN_NOT_PURCHASABLE";

    public PlanNotPurchasableException(string planId, string message)
        : base(message)
    {
        PlanId = planId;
    }

    public string PlanId { get; }
}

/// <summary>
/// S06 (FIND-107): billing is not configured in this environment (no Stripe secret key, webhook
/// secret or publishable key), so an action that needs Stripe cannot run. Controllers answer
/// <c>503 BILLING_UNAVAILABLE</c> (see <see cref="Filters.RequiresBillingAttribute"/>); reads that
/// degrade (plans, status, usage, billing history) never throw it.
/// An <see cref="InvalidOperationException"/>, the type the old "Stripe is not configured" guard threw.
/// </summary>
public sealed class BillingUnavailableException : InvalidOperationException
{
    public const string ErrorCode = "BILLING_UNAVAILABLE";

    public const string DefaultMessage =
        "Billing is unavailable right now: payments are not configured on this server. Nothing has been charged.";

    public BillingUnavailableException(string? message = null)
        : base(message ?? DefaultMessage)
    {
    }
}

/// <summary>
/// S12 (FIND-105): the user's plan is complimentary — an admin grant (<c>Source = admin_grant</c>)
/// with no Stripe subscription behind it — so a Stripe action (change plan, cancel) has nothing to
/// act on. Thrown before any Stripe call; controllers answer <c>409 COMPLIMENTARY_PLAN</c>. The
/// user can still buy a plan through checkout (it supersedes the grant, S02); ending or changing
/// the grant itself is an admin action.
/// </summary>
public sealed class ComplimentaryPlanException : InvalidOperationException
{
    public const string ErrorCode = "COMPLIMENTARY_PLAN";

    public const string DefaultMessage =
        "Your plan is complimentary, so there is no paid subscription to change or cancel. " +
        "Contact support to change it, or choose a paid plan on the pricing page.";

    public ComplimentaryPlanException(string? message = null)
        : base(message ?? DefaultMessage)
    {
    }
}
