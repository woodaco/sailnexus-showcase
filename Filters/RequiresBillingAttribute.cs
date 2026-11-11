using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using SailNexus.DTOs.Common;
using SailNexus.Services.Users;

namespace SailNexus.Filters;

/// <summary>
/// S06 (FIND-107): marks an action that cannot run without Stripe. When
/// <see cref="IBillingAvailability.IsAvailable"/> is false the action is not invoked and the
/// caller gets <c>503</c> with the canonical envelope
/// <c>{ success: false, error: { code: "BILLING_UNAVAILABLE", message } }</c>, which the SPA
/// renders as "billing unavailable" instead of a generic failure.
///
/// Runs after authentication/authorization (an anonymous caller still gets 401) and after
/// model validation. Reads that degrade without Stripe — <c>/plans</c>, <c>/status</c>,
/// <c>/usage</c>, billing history — deliberately do not carry it;
/// <c>PurchasablePlansAndBillingAvailabilityTests.RequiresBilling_IsOnExactlyTheBillingActions</c> pins which actions do.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class RequiresBillingAttribute : Attribute, IAsyncActionFilter
{
    public Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var availability = context.HttpContext.RequestServices.GetService<IBillingAvailability>();
        if (availability is { IsAvailable: true })
        {
            return next();
        }

        context.Result = Unavailable();
        return Task.CompletedTask;
    }

    /// <summary>The 503 <c>BILLING_UNAVAILABLE</c> answer, for callers that detect the state themselves.</summary>
    public static ObjectResult Unavailable(string? message = null) =>
        new(ApiResponse.Fail(message ?? BillingUnavailableException.DefaultMessage, BillingUnavailableException.ErrorCode))
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
        };
}
