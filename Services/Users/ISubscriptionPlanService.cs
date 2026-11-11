using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// Read-only catalog of subscription plans — exposed to anonymous /pricing
/// and authenticated /api/subscription/plans + /api/admin/subscriptions/plans.
/// Replaces the corresponding slice of the old <c>ISubscriptionService</c>
/// god-interface (formerly served by
/// <c>SubscriptionManagementService.Plans.cs</c>).
/// </summary>
public interface ISubscriptionPlanService
{
    Task<List<SubscriptionPlanDto>> GetAvailablePlansAsync();
    List<string> GetPlanFeatures(string planId);
}
