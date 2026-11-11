namespace SailNexus.Services.Users;

/// <summary>
/// S03 (FIND-083): thrown by <see cref="ISubscriptionCheckoutService.CreateCheckoutSessionAsync"/>
/// when the user already has a live Stripe subscription (active, trialing, past_due or unpaid,
/// not ended). A second Checkout would create a second Stripe subscription that bills alongside
/// the first; plan changes go through the subscription-update path instead.
/// The controller maps it to <c>409 SUBSCRIPTION_EXISTS</c>.
/// </summary>
public sealed class SubscriptionExistsException : Exception
{
    public const string ErrorCode = "SUBSCRIPTION_EXISTS";

    public SubscriptionExistsException(int userId, string currentPlanId, string currentStatus, string requestedPlanId)
        : base($"You already have a {currentPlanId} subscription ({currentStatus}). "
               + "Change your plan from Billing instead of starting a new checkout.")
    {
        UserId = userId;
        CurrentPlanId = currentPlanId;
        CurrentStatus = currentStatus;
        RequestedPlanId = requestedPlanId;
    }

    public int UserId { get; }

    public string CurrentPlanId { get; }

    public string CurrentStatus { get; }

    public string RequestedPlanId { get; }
}
