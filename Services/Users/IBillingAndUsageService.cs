using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// Billing-history, usage-statistics, upcoming-invoice, and the controller-DTO
/// wrappers (<c>SubscribeUserAsync</c> / <c>CancelSubscriptionAsync(req)</c>
/// / <c>UpdateSubscriptionAsync(req)</c>) that the SPA's
/// <c>/api/subscription/*</c> endpoints call. Replaces the corresponding
/// slice of the old <c>ISubscriptionService</c> god-interface (formerly served
/// by <c>SubscriptionManagementService.BillingAndUsage.cs</c>).
///
/// Implemented on top of <see cref="ISubscriptionLifecycleService"/> for the
/// DTO-wrapper paths and <see cref="ISubscriptionStripeContext"/> +
/// <see cref="ISubscriptionUsageTracker"/> for billing/usage reads.
/// </summary>
public interface IBillingAndUsageService
{
    Task<List<BillingHistoryDto>> GetBillingHistoryAsync(int userId);
    Task<List<BillingHistoryDto>> GetBillingHistoryAsync(int userId, int page, int pageSize);
    Task<UsageStatisticsDto> GetUsageStatisticsAsync(int userId);
    Task<UpcomingBillingDto> GetUpcomingBillingAsync(int userId);

    Task<SubscriptionResultDto> SubscribeUserAsync(int userId, SubscribeRequestDto request);
    Task<CancellationResultDto> CancelSubscriptionAsync(int userId, CancelSubscriptionRequestDto request);
    Task<SubscriptionResultDto> UpdateSubscriptionAsync(int userId, UpdateSubscriptionRequestDto request);
}
