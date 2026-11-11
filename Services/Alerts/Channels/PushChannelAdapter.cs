using System.Text.Json;
using Microsoft.Extensions.Logging;
using SailNexus.DTOs.Notifications;
using SailNexus.Models.Notifications;
using SailNexus.Services.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Push channel. Fans out the notification event to every active
/// <c>PushSubscription</c> the user has registered, via the Web Push
/// (VAPID / RFC 8030) stack in <see cref="IWebPushService"/>.
///
/// On <c>404 Not Found</c> / <c>410 Gone</c> from the push service the
/// underlying subscription is flipped to <c>IsActive = false</c> inside the
/// service — from the dispatcher's perspective the send still "succeeded"
/// partially as long as any subscription took delivery. A send with no
/// active subscriptions returns a <see cref="ChannelSendResult.Skipped"/>
/// rather than failing so quiet-by-default users don't inflate error counts.
/// </summary>
public sealed class PushChannelAdapter : INotificationChannelAdapter
{
    private readonly IWebPushService _webPushService;
    private readonly ILogger<PushChannelAdapter> _logger;

    public PushChannelAdapter(
        IWebPushService webPushService,
        ILogger<PushChannelAdapter> logger)
    {
        _webPushService = webPushService;
        _logger = logger;
    }

    public DeliveryChannel Channel => DeliveryChannel.Push;

    public async Task<ChannelSendResult> SendDigestAsync(
        DigestBatch batch,
        IReadOnlyList<NotificationEvent> events,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        if (events.Count == 0) return ChannelSendResult.SkippedEmpty;

        var headline = events
            .OrderByDescending(e => (byte)e.Severity)
            .ThenByDescending(e => e.CreatedAt)
            .First();
        var remaining = events.Count - 1;

        var body = remaining > 0
            ? $"{Truncate(headline.Title, 60)}; {remaining} more"
            : Truncate(headline.Title, 80);

        var payload = new WebPushPayload
        {
            Title = $"{events.Count} new alert{(events.Count == 1 ? "" : "s")}",
            Body = body,
            Url = $"/app/notifications?since={batch.OpenedAt:o}",
            Icon = "/favicon.png",
            Tag = $"sailnexus-digest-{batch.Id}",
        };

        WebPushSendResult result;
        try
        {
            result = await _webPushService.SendAsync(config.UserId, payload, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "PushChannelAdapter digest HTTP failure for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"web_push_http_exception: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "PushChannelAdapter digest invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"web_push_invalid_state: {ex.Message}");
        }

        if (result.Skipped)
            return ChannelSendResult.Skipped(result.SkipReason ?? "skipped");
        if (result.SentCount == 0 && result.FailedCount > 0)
            return ChannelSendResult.TransientFailure(
                $"web_push_all_failed: sent=0 failed={result.FailedCount} disabled={result.DisabledCount}");
        if (result.SentCount == 0 && result.DisabledCount > 0)
            return ChannelSendResult.Skipped("all_subscriptions_retired");

        return ChannelSendResult.Succeeded(providerMessageId: $"webpush-digest:{result.SentCount}");
    }

    private static string Truncate(string s, int maxLength)
    {
        if (string.IsNullOrEmpty(s) || s.Length <= maxLength) return s;
        return s[..(maxLength - 1)] + "…";
    }

    public async Task<ChannelSendResult> SendAsync(
        NotificationEvent evt,
        ResolvedChannelConfig config,
        CancellationToken cancellationToken)
    {
        var payload = new WebPushPayload
        {
            Title = evt.Title,
            Body = evt.Body,
            Url = BuildDeepLinkUrl(evt),
            Icon = "/favicon.png",
            Tag = $"sailnexus-{evt.Kind}-{evt.Id}"
        };

        WebPushSendResult result;
        try
        {
            result = await _webPushService.SendAsync(config.UserId, payload, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogWarning(ex, "PushChannelAdapter HTTP failure for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"web_push_http_exception: {ex.Message}");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "PushChannelAdapter invalid state for user {UserId}", config.UserId);
            return ChannelSendResult.TransientFailure($"web_push_invalid_state: {ex.Message}");
        }

        if (result.Skipped)
            return ChannelSendResult.Skipped(result.SkipReason ?? "skipped");

        if (result.SentCount == 0 && result.FailedCount > 0)
            return ChannelSendResult.TransientFailure(
                $"web_push_all_failed: sent=0 failed={result.FailedCount} disabled={result.DisabledCount}");

        if (result.SentCount == 0 && result.DisabledCount > 0)
            return ChannelSendResult.Skipped("all_subscriptions_retired");

        return ChannelSendResult.Succeeded(providerMessageId: $"webpush:{result.SentCount}");
    }

    private static string BuildDeepLinkUrl(NotificationEvent evt)
    {
        // Matcher-supplied actionUrl wins (lets MarketWatch deep-link to
        // /app/market, future kinds to their own routes, etc.). Falls back to
        // the boat page when a primary boat is attached, then to the inbox.
        var payloadUrl = TryExtractActionUrl(evt.PayloadJson);
        if (payloadUrl is not null) return payloadUrl;

        if (evt.PrimaryBoatListingId is int boatId)
            return $"/app/boats/{boatId}";

        return "/app/notifications";
    }

    private static string? TryExtractActionUrl(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (!doc.RootElement.TryGetProperty("actionUrl", out var prop)) return null;
            if (prop.ValueKind != JsonValueKind.String) return null;
            var url = prop.GetString();
            // Only accept same-origin relative paths to avoid open-redirect via
            // crafted payloads.
            if (string.IsNullOrEmpty(url) || !url.StartsWith('/')) return null;
            return url;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
