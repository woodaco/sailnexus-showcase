using System.Threading;
using System.Threading.Tasks;
using SailNexus.DTOs.Notifications;
using PushSubscriptionEntity = SailNexus.Models.Notifications.PushSubscription;

namespace SailNexus.Services.Notifications;

/// <summary>
/// Web Push (VAPID / RFC 8030) orchestrator — the single home for subscribe,
/// unsubscribe, admin key-management, and the fan-out send call invoked by
/// <see cref="Services.Alerts.Channels.PushChannelAdapter"/>.
/// </summary>
public interface IWebPushService
{
    /// <summary>Persist (or refresh) a browser subscription for the given user.</summary>
    Task<PushSubscriptionEntity> SubscribeAsync(
        int userId,
        PushSubscriptionRequest request,
        string? userAgent,
        CancellationToken ct);

    /// <summary>Mark a subscription inactive by endpoint. Returns the number of rows updated.</summary>
    Task<int> UnsubscribeAsync(int userId, string endpoint, CancellationToken ct);

    /// <summary>Fan out a payload to every active subscription of the user.</summary>
    Task<WebPushSendResult> SendAsync(int userId, WebPushPayload payload, CancellationToken ct);
    Task<VapidPublicKeyResponse> GetPublicKeyAsync(CancellationToken ct);

    /// <summary>
    /// Admin-only. Generate a VAPID key-pair if one is missing, persist it,
    /// and flip <c>Enabled</c> to true. Returns the current (post-ensure)
    /// key-pair including the private key so an admin can mirror it into a
    /// secret store if desired.
    /// </summary>
    Task<VapidKeyPair> EnsureKeypairAsync(CancellationToken ct);

    /// <summary>Admin-only: regenerate even if keys already exist (invalidates all active subscriptions).</summary>
    Task<VapidKeyPair> RegenerateKeypairAsync(CancellationToken ct);
}
