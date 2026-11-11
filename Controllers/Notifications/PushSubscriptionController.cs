using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Filters;
using SailNexus.Services.Notifications;

namespace SailNexus.Controllers.Notifications;

[ApiController]
[Route("api/push")]
[Authorize]
public class PushSubscriptionController : ApiControllerBase
{
    private readonly IWebPushService _webPushService;
    private readonly SailboatNexusContext _db;
    private readonly ILogger<PushSubscriptionController> _logger;

    public PushSubscriptionController(
        IWebPushService webPushService,
        SailboatNexusContext db,
        ILogger<PushSubscriptionController> logger)
    {
        _webPushService = webPushService;
        _db = db;
        _logger = logger;
    }

    [HttpGet("public-key")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<VapidPublicKeyResponse>>> GetPublicKey(CancellationToken ct)
    {
        var response = await _webPushService.GetPublicKeyAsync(ct);
        return Ok(ApiResponse<VapidPublicKeyResponse>.Ok(response));
    }

    [HttpPost("subscribe")]
    public async Task<ActionResult<ApiResponse<PushSubscriptionResponse>>> Subscribe(
        [FromBody] PushSubscriptionRequest request,
        CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<PushSubscriptionResponse>.Unauthorized());

        var ua = Request.Headers.UserAgent.ToString();
        if (string.IsNullOrWhiteSpace(ua)) ua = null;

        var created = await _webPushService.SubscribeAsync(userId.Value, request, ua, ct);
        return Ok(ApiResponse<PushSubscriptionResponse>.Ok(new PushSubscriptionResponse
        {
            Id = created.Id,
            Endpoint = created.Endpoint,
            UserAgent = created.UserAgent,
            CreatedAt = created.CreatedAt,
            LastSeenAt = created.LastSeenAt,
            IsActive = created.IsActive
        }));
    }

    [HttpDelete("unsubscribe")]
    public async Task<ActionResult<ApiResponse<UnsubscribeResponse>>> Unsubscribe(
        [FromBody] PushUnsubscribeRequest request,
        CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<UnsubscribeResponse>.Unauthorized());

        var count = await _webPushService.UnsubscribeAsync(userId.Value, request.Endpoint, ct);
        return Ok(ApiResponse<UnsubscribeResponse>.Ok(new UnsubscribeResponse(count)));
    }

    // Rate-limit the self-service test push: without this any authenticated
    // user can spam server-side WebPush sends and drain the VAPID quota.
    [HttpPost("test")]
    [AuthRateLimit(5, 1, "push-test")]
    public async Task<ActionResult<ApiResponse<WebPushSendResult>>> SendTest(CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<WebPushSendResult>.Unauthorized());

        var result = await _webPushService.SendAsync(userId.Value, new WebPushPayload
        {
            Title = "SailNexus test push",
            Body = "If you see this, your browser is correctly subscribed.",
            Url = "/app/settings?section=notifications",
            Tag = "sailnexus-test-push"
        }, ct);
        return Ok(ApiResponse<WebPushSendResult>.Ok(result));
    }

    [HttpGet("subscriptions")]
    public async Task<ActionResult<ApiResponse<List<PushSubscriptionResponse>>>> ListSubscriptions(CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<List<PushSubscriptionResponse>>.Unauthorized());

        var subs = await _db.PushSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId.Value)
            .OrderByDescending(s => s.LastSeenAt)
            .Select(s => new PushSubscriptionResponse
            {
                Id = s.Id,
                Endpoint = s.Endpoint,
                UserAgent = s.UserAgent,
                CreatedAt = s.CreatedAt,
                LastSeenAt = s.LastSeenAt,
                IsActive = s.IsActive
            })
            .ToListAsync(ct);
        return Ok(ApiResponse<List<PushSubscriptionResponse>>.Ok(subs));
    }

    private async Task<int?> ResolveBusinessUserIdAsync(CancellationToken ct)
    {
        var aspNetUserId = GetCurrentUserId();
        if (string.IsNullOrEmpty(aspNetUserId)) return null;
        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.AspNetUserId == aspNetUserId, ct);
        return user?.Id;
    }
}

[ApiController]
[Route("api/admin/push")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class AdminPushController : ApiControllerBase
{
    private readonly IWebPushService _webPushService;
    private readonly SailboatNexusContext _db;
    private readonly ILogger<AdminPushController> _logger;

    public AdminPushController(
        IWebPushService webPushService,
        SailboatNexusContext db,
        ILogger<AdminPushController> logger)
    {
        _webPushService = webPushService;
        _db = db;
        _logger = logger;
    }

    // The VAPID private key is a server-only signing secret — it is never
    // returned to the client (it would be readable from the DOM via DevTools /
    // XSS / a shared screen). All key endpoints return VapidKeyStatus, which
    // exposes only HasPrivateKey.
    private static VapidKeyStatus ToStatus(VapidKeyPair kp) => new()
    {
        PublicKey = kp.PublicKey,
        Subject = kp.Subject,
        Enabled = kp.Enabled,
        GeneratedAt = kp.GeneratedAt,
        HasPrivateKey = !string.IsNullOrEmpty(kp.PrivateKey),
    };

    [HttpGet("keys")]
    public async Task<ActionResult<ApiResponse<VapidKeyStatus>>> GetKeys(CancellationToken ct)
    {
        // We explicitly do NOT auto-generate a keypair on GET — that's what the
        // POST below is for. Read the row directly instead.
        var row = await _db.PushNotificationConfigurations
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .FirstOrDefaultAsync(ct);
        if (row is null)
        {
            return Ok(ApiResponse<VapidKeyStatus>.Ok(new VapidKeyStatus
            {
                PublicKey = "",
                Subject = "mailto:admin@sailnexus.local",
                Enabled = false,
                GeneratedAt = null,
                HasPrivateKey = false
            }));
        }
        return Ok(ApiResponse<VapidKeyStatus>.Ok(new VapidKeyStatus
        {
            PublicKey = row.VapidPublicKey ?? "",
            Subject = row.VapidSubject,
            Enabled = row.Enabled,
            GeneratedAt = row.GeneratedAt,
            HasPrivateKey = !string.IsNullOrEmpty(row.VapidPrivateKey)
        }));
    }

    [HttpPost("generate-keys")]
    public async Task<ActionResult<ApiResponse<VapidKeyStatus>>> GenerateKeys(CancellationToken ct)
    {
        var result = await _webPushService.EnsureKeypairAsync(ct);
        return Ok(ApiResponse<VapidKeyStatus>.Ok(ToStatus(result)));
    }

    [HttpPost("regenerate-keys")]
    public async Task<ActionResult<ApiResponse<VapidKeyStatus>>> RegenerateKeys(CancellationToken ct)
    {
        var result = await _webPushService.RegenerateKeypairAsync(ct);
        return Ok(ApiResponse<VapidKeyStatus>.Ok(ToStatus(result)));
    }

    [HttpPost("test/{userId:int}")]
    public async Task<ActionResult<ApiResponse<WebPushSendResult>>> SendTestToUser(int userId, CancellationToken ct)
    {
        var exists = await _db.Users.AnyAsync(u => u.Id == userId, ct);
        if (!exists) return NotFound(ApiResponse<WebPushSendResult>.NotFound($"User {userId} not found."));

        var result = await _webPushService.SendAsync(userId, new WebPushPayload
        {
            Title = "SailNexus admin test",
            Body = "Admin-triggered test push. You're subscribed.",
            Url = "/app/notifications",
            Tag = "sailnexus-admin-test"
        }, ct);
        return Ok(ApiResponse<WebPushSendResult>.Ok(result));
    }
}

public record UnsubscribeResponse(int Disabled);
