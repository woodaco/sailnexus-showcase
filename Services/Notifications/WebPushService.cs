using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Models.Configuration;
using WebPush;
using PushSubscriptionEntity = SailNexus.Models.Notifications.PushSubscription;

namespace SailNexus.Services.Notifications;

/// <summary>
/// Web Push (VAPID / RFC 8030) service. Stateless beyond the EF context; safe
/// to scope-resolve from the channel adapter and the push controller.
///
/// Delivery: encrypts the JSON payload per message with the recipient's
/// p256dh+auth using <see cref="WebPushClient"/> and POSTs to the subscription's
/// endpoint. On <c>404 Not Found</c> / <c>410 Gone</c> the endpoint is retired
/// (subscription flipped to <see cref="PushSubscriptionEntity.IsActive"/> = false)
/// per RFC 8030 §7.3.
/// </summary>
public sealed class WebPushService : IWebPushService
{
    private const int UserAgentMaxLength = 200;

    private readonly SailboatNexusContext _db;
    private readonly ILogger<WebPushService> _logger;

    private static readonly JsonSerializerOptions PayloadJson = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public WebPushService(SailboatNexusContext db, ILogger<WebPushService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<PushSubscriptionEntity> SubscribeAsync(
        int userId,
        PushSubscriptionRequest request,
        string? userAgent,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var existing = await _db.PushSubscriptions
            .FirstOrDefaultAsync(s => s.Endpoint == request.Endpoint, ct);

        if (existing is null)
        {
            var created = new PushSubscriptionEntity
            {
                UserId = userId,
                Endpoint = request.Endpoint,
                P256dh = request.Keys.P256dh,
                Auth = request.Keys.Auth,
                UserAgent = Truncate(userAgent, UserAgentMaxLength),
                CreatedAt = now,
                LastSeenAt = now,
                IsActive = true
            };
            _db.PushSubscriptions.Add(created);
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "WebPush subscription created for user {UserId} (endpoint host {Host})",
                userId, SafeHost(request.Endpoint));
            return created;
        }

        // Re-subscription on same browser: update keys, bind to current user,
        // refresh activity. Endpoint is globally unique so this is idempotent.
        existing.UserId = userId;
        existing.P256dh = request.Keys.P256dh;
        existing.Auth = request.Keys.Auth;
        existing.UserAgent = Truncate(userAgent, UserAgentMaxLength) ?? existing.UserAgent;
        existing.LastSeenAt = now;
        existing.IsActive = true;
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation(
            "WebPush subscription refreshed for user {UserId} (endpoint host {Host})",
            userId, SafeHost(request.Endpoint));
        return existing;
    }

    public async Task<int> UnsubscribeAsync(int userId, string endpoint, CancellationToken ct)
    {
        var row = await _db.PushSubscriptions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.Endpoint == endpoint, ct);
        if (row is null) return 0;
        row.IsActive = false;
        row.LastSeenAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        return 1;
    }

    public async Task<WebPushSendResult> SendAsync(int userId, WebPushPayload payload, CancellationToken ct)
    {
        var config = await LoadConfigAsync(ct);
        if (config is null || !config.Enabled
            || string.IsNullOrWhiteSpace(config.VapidPublicKey)
            || string.IsNullOrWhiteSpace(config.VapidPrivateKey))
        {
            return WebPushSendResult.Skip("push_disabled_or_unconfigured");
        }

        var subscriptions = await _db.PushSubscriptions
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync(ct);

        if (subscriptions.Count == 0)
            return WebPushSendResult.Skip("no_active_subscriptions");

        var vapid = new VapidDetails(config.VapidSubject, config.VapidPublicKey!, config.VapidPrivateKey!);
        var client = new WebPushClient();
        var body = JsonSerializer.Serialize(payload, PayloadJson);

        var result = new WebPushSendResult();
        foreach (var sub in subscriptions)
        {
            var detail = new WebPushSendDetail
            {
                SubscriptionId = sub.Id,
                Endpoint = sub.Endpoint
            };

            try
            {
                var webPushSub = new WebPush.PushSubscription(sub.Endpoint, sub.P256dh, sub.Auth);
                await client.SendNotificationAsync(webPushSub, body, vapid, ct);
                sub.LastSeenAt = DateTime.UtcNow;
                detail.Success = true;
                detail.StatusCode = (int)HttpStatusCode.Created;
                result.SentCount++;
            }
            catch (WebPushException ex)
            {
                detail.Success = false;
                detail.StatusCode = (int)ex.StatusCode;
                detail.Error = ex.Message;

                if (ex.StatusCode == HttpStatusCode.NotFound
                    || ex.StatusCode == HttpStatusCode.Gone)
                {
                    sub.IsActive = false;
                    sub.LastSeenAt = DateTime.UtcNow;
                    detail.Disabled = true;
                    result.DisabledCount++;
                    _logger.LogInformation(
                        "WebPush endpoint retired (HTTP {Status}) for subscription {Id} user {UserId}",
                        (int)ex.StatusCode, sub.Id, userId);
                }
                else
                {
                    result.FailedCount++;
                    _logger.LogWarning(ex,
                        "WebPush send failed (HTTP {Status}) for subscription {Id} user {UserId}",
                        (int)ex.StatusCode, sub.Id, userId);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (HttpRequestException ex)
            {
                detail.Success = false;
                detail.Error = ex.Message;
                result.FailedCount++;
                _logger.LogWarning(ex,
                    "WebPush send HTTP failure for subscription {Id} user {UserId}",
                    sub.Id, userId);
            }
            catch (InvalidOperationException ex)
            {
                detail.Success = false;
                detail.Error = ex.Message;
                result.FailedCount++;
                _logger.LogWarning(ex,
                    "WebPush send invalid state for subscription {Id} user {UserId}",
                    sub.Id, userId);
            }

            result.Details.Add(detail);
        }

        await _db.SaveChangesAsync(ct);
        return result;
    }

    public async Task<VapidPublicKeyResponse> GetPublicKeyAsync(CancellationToken ct)
    {
        var config = await LoadConfigAsync(ct);
        if (config is null || !config.Enabled || string.IsNullOrWhiteSpace(config.VapidPublicKey))
            return new VapidPublicKeyResponse { PublicKey = "", Enabled = false };
        return new VapidPublicKeyResponse { PublicKey = config.VapidPublicKey!, Enabled = true };
    }

    public async Task<VapidKeyPair> EnsureKeypairAsync(CancellationToken ct)
    {
        var config = await LoadOrCreateConfigAsync(ct);
        if (string.IsNullOrWhiteSpace(config.VapidPublicKey)
            || string.IsNullOrWhiteSpace(config.VapidPrivateKey))
        {
            var keys = VapidHelper.GenerateVapidKeys();
            config.VapidPublicKey = keys.PublicKey;
            config.VapidPrivateKey = keys.PrivateKey;
            config.GeneratedAt = DateTime.UtcNow;
            config.Enabled = true;
            await _db.SaveChangesAsync(ct);
            _logger.LogInformation("VAPID keypair generated and persisted");
        }
        return ToKeyPair(config);
    }

    public async Task<VapidKeyPair> RegenerateKeypairAsync(CancellationToken ct)
    {
        var config = await LoadOrCreateConfigAsync(ct);
        var keys = VapidHelper.GenerateVapidKeys();
        config.VapidPublicKey = keys.PublicKey;
        config.VapidPrivateKey = keys.PrivateKey;
        config.GeneratedAt = DateTime.UtcNow;
        config.Enabled = true;

        // Any persisted subscriptions were encrypted for the old public key's
        // application-server identity — when the key rotates, subscriptions
        // will start rejecting with 401/403 on the next send. Proactively
        // retire them so the UI reflects a clean slate.
        var activeSubs = await _db.PushSubscriptions
            .Where(s => s.IsActive)
            .ToListAsync(ct);
        foreach (var s in activeSubs)
        {
            s.IsActive = false;
            s.LastSeenAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(ct);
        _logger.LogWarning(
            "VAPID keypair rotated — {Count} existing subscriptions retired",
            activeSubs.Count);
        return ToKeyPair(config);
    }

    private async Task<PushNotificationConfiguration?> LoadConfigAsync(CancellationToken ct) =>
        await _db.PushNotificationConfigurations
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(ct);

    private async Task<PushNotificationConfiguration> LoadOrCreateConfigAsync(CancellationToken ct)
    {
        var config = await _db.PushNotificationConfigurations
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(ct);
        if (config is not null) return config;

        config = PushNotificationConfiguration.CreateDefault();
        _db.PushNotificationConfigurations.Add(config);
        await _db.SaveChangesAsync(ct);
        return config;
    }

    private static VapidKeyPair ToKeyPair(PushNotificationConfiguration config) => new()
    {
        PublicKey = config.VapidPublicKey ?? "",
        PrivateKey = config.VapidPrivateKey ?? "",
        Subject = config.VapidSubject,
        Enabled = config.Enabled,
        GeneratedAt = config.GeneratedAt
    };

    private static string? Truncate(string? value, int max) =>
        string.IsNullOrEmpty(value) ? value : (value.Length <= max ? value : value[..max]);

    private static string SafeHost(string url)
    {
        try { return new Uri(url).Host; }
        catch (UriFormatException) { return "unparseable"; }
    }
}
