using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Models.Notifications;

namespace SailNexus.Controllers.Notifications;

/// <summary>
/// Read + mark-read surface for the inbox feed backed by
/// <see cref="NotificationEvent"/>. Paginated GET drives the bell dropdown's
/// initial badge count + /app/notifications history; the mark-read POST is
/// idempotent so the SPA can call it freely on render without double-counting.
/// Writes themselves originate in the alert matcher / dispatcher pipeline —
/// this controller is read-only with the exception of the <c>ReadAt</c> flip.
/// </summary>
[ApiController]
[Route("api/notifications")]
[Authorize]
public sealed class NotificationEventsController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly ILogger<NotificationEventsController> _logger;

    public NotificationEventsController(
        SailboatNexusContext db,
        ILogger<NotificationEventsController> logger)
    {
        _db = db;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<NotificationEventDto>>>> List(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized();

        page = page < 1 ? 1 : page;
        pageSize = pageSize switch
        {
            < 1 => 25,
            > 100 => 100,
            _ => pageSize,
        };

        var query = _db.NotificationEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId.Value && e.DismissedAt == null)
            .OrderByDescending(e => e.CreatedAt);

        var totalCount = await query.CountAsync(ct);

        // Pull PayloadJson so the deep link can prefer the producer's intended
        // actionUrl (set in-memory below — JSON can't be parsed in the EF Select).
        var rows = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(e => new
            {
                e.Id,
                e.Kind,
                e.Severity,
                e.Title,
                e.Body,
                e.CreatedAt,
                e.ReadAt,
                e.PrimaryBoatListingId,
                e.PayloadJson,
            })
            .ToListAsync(ct);

        var items = rows.Select(e => new NotificationEventDto
        {
            Id = e.Id,
            Kind = e.Kind.ToString(),
            Severity = e.Severity.ToString(),
            Title = e.Title,
            Body = e.Body,
            CreatedUtc = e.CreatedAt,
            ReadAt = e.ReadAt,
            DeepLinkUrl = ResolveDeepLinkUrl(e.PayloadJson, e.PrimaryBoatListingId),
        }).ToList();

        var paged = PagedResult<NotificationEventDto>.Create(items, totalCount, page, pageSize);
        return Ok(ApiResponse<PagedResult<NotificationEventDto>>.Ok(paged));
    }

    [HttpPost("{id:long}/mark-read")]
    public async Task<ActionResult<ApiResponse<MarkReadResultDto>>> MarkRead(
        long id,
        CancellationToken ct = default)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized();

        var evt = await _db.NotificationEvents
            .FirstOrDefaultAsync(e => e.Id == id && e.UserId == userId.Value, ct);

        if (evt is null)
        {
            return NotFound(ApiResponse<MarkReadResultDto>.NotFound($"Notification {id} not found"));
        }

        if (evt.ReadAt.HasValue)
        {
            return Ok(ApiResponse<MarkReadResultDto>.Ok(
                new MarkReadResultDto(evt.Id, evt.ReadAt.Value, AlreadyRead: true)));
        }

        var now = DateTime.UtcNow;
        evt.ReadAt = now;
        await _db.SaveChangesAsync(ct);

        return Ok(ApiResponse<MarkReadResultDto>.Ok(
            new MarkReadResultDto(evt.Id, now, AlreadyRead: false)));
    }

    /// <summary>
    /// Mark every unread notification for the caller as read in a single
    /// statement. Replaces the SPA's previous fan-out of N individual
    /// <c>mark-read</c> POSTs (racy + wasteful). Mirrors the SignalR hub's
    /// <c>MarkAllNotificationsAsRead</c> logic.
    /// </summary>
    [HttpPost("mark-all-read")]
    public async Task<ActionResult<ApiResponse<MarkAllReadResultDto>>> MarkAllRead(CancellationToken ct = default)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized();

        var now = DateTime.UtcNow;
        var marked = await _db.NotificationEvents
            .Where(e => e.UserId == userId.Value && e.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ReadAt, _ => now), ct);

        return Ok(ApiResponse<MarkAllReadResultDto>.Ok(new MarkAllReadResultDto(marked, now)));
    }

    /// <summary>
    /// Where clicking the notification should navigate. Prefers the producer's
    /// own <c>actionUrl</c> from the payload (e.g. MarketWatch → <c>/app/market</c>),
    /// then the primary boat listing, then the notifications hub. Previously the
    /// non-boat fallback was <c>/app/notifications/{id}</c> — a route that does
    /// not exist, so every system/market/cluster notification 404'd on click.
    /// </summary>
    private static string ResolveDeepLinkUrl(string? payloadJson, int? primaryBoatListingId)
    {
        var actionUrl = TryExtractActionUrl(payloadJson);
        if (!string.IsNullOrWhiteSpace(actionUrl)) return actionUrl!;
        if (primaryBoatListingId.HasValue) return $"/app/boat-listings/{primaryBoatListingId.Value}";
        return "/app/notifications";
    }

    /// <summary>
    /// Reads a payload's <c>actionUrl</c>, accepting only app-internal deep
    /// links (<c>/app/...</c>) so a notification can never navigate the SPA to
    /// an arbitrary external URL. Malformed payloads yield null.
    /// </summary>
    private static string? TryExtractActionUrl(string? payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson)) return null;
        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("actionUrl", out var prop)
                && prop.ValueKind == JsonValueKind.String)
            {
                var url = prop.GetString();
                if (!string.IsNullOrWhiteSpace(url) && url!.StartsWith("/app/", StringComparison.Ordinal))
                    return url;
            }
        }
        catch (JsonException)
        {
            // Malformed payload — fall back to the boat/hub default.
        }
        return null;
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
