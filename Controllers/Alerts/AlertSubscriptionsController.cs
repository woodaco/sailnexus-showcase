using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Alerts;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Alerts;
using SailNexus.Models.Catalog;
using SailNexus.Models.Notifications;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Alerts;

/// <summary>
/// User-facing CRUD for <see cref="AlertSubscription"/>. This is the single
/// canonical surface for creating, listing, editing, pausing, resuming, and
/// deleting alert subscriptions. All routes are authenticated; pro-tier
/// gating and criteria validation happen inside
/// <see cref="IAlertSubscriptionManager"/>.
/// </summary>
[ApiController]
[Route("api/alert-subscriptions")]
[Authorize]
public class AlertSubscriptionsController : ApiControllerBase
{
    private readonly IAlertSubscriptionManager _manager;
    private readonly IUserService _userService;
    private readonly ISubscriptionEnforcementService _enforcement;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<AlertSubscriptionsController> _logger;

    public AlertSubscriptionsController(
        IAlertSubscriptionManager manager,
        IUserService userService,
        ISubscriptionEnforcementService enforcement,
        SailboatNexusContext context,
        ILogger<AlertSubscriptionsController> logger)
    {
        _manager = manager;
        _userService = userService;
        _enforcement = enforcement;
        _context = context;
        _logger = logger;
    }

    private async Task<int> GetUserIdAsync()
    {
        var aspNetUserId = GetRequiredCurrentUserId();
        return await _userService.GetUserIdAsync(aspNetUserId);
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<AlertSubscriptionDto>>>> List(
        [FromQuery] AlertSubscriptionKind? kind,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var userId = await GetUserIdAsync();
        var result = await _manager.ListAsync(userId, kind, cancellationToken);
        return Ok(ApiResponse<PagedResult<AlertSubscriptionDto>>.Ok(result.ToPagedResult(page, pageSize)));
    }

    /// <summary>
    /// Header summary for the alerts page: grouped alert-subscription counts,
    /// a 7-day rolling count of delivered notification events, and the caller's
    /// effective tier limits (admin bypass + Pro AI flag baked in via
    /// <see cref="ISubscriptionEnforcementService.GetLimitsAsync"/>).
    ///
    /// <c>TierLimits.MaxWatchedBoats</c> and <c>MaxSavedSearches</c> use
    /// <c>null</c> to represent "unlimited" (admin or Pro+); otherwise carry
    /// the finite cap. <c>SmartDiscoveriesEnabled</c> mirrors
    /// <c>SubscriptionLimits.CanUseAI</c>, which is true for admins, Pro, and
    /// Enterprise tiers.
    /// </summary>
    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<MonitoringSummaryDto>>> Summary(CancellationToken cancellationToken)
    {
        var userId = await GetUserIdAsync();

        var limits = await _enforcement.GetLimitsAsync(userId);
        var counts = await _manager.GetCountsByGroupAsync(userId, cancellationToken);

        var matchesSince = DateTime.UtcNow.AddDays(-7);
        var matchesThisWeek = await _context.NotificationEvents
            .AsNoTracking()
            .CountAsync(e => e.UserId == userId && e.CreatedAt >= matchesSince, cancellationToken);

        var maxWatched = (limits.IsAdmin || limits.MaxAlerts == -1)
            ? (int?)null
            : limits.MaxAlerts;
        var maxSavedSearches = (limits.IsAdmin || limits.MaxSavedSearches == -1)
            ? (int?)null
            : limits.MaxSavedSearches;

        return Ok(ApiResponse<MonitoringSummaryDto>.Ok(new MonitoringSummaryDto
        {
            WatchedBoats = counts.WatchedBoats,
            SavedSearches = counts.SavedSearches,
            SmartDiscoveries = counts.SmartDiscoveries,
            MatchesThisWeek = matchesThisWeek,
            TierLimits = new TierLimitsDto
            {
                MaxWatchedBoats = maxWatched,
                MaxSavedSearches = maxSavedSearches,
                SmartDiscoveriesEnabled = limits.CanUseAI,
            },
        }));
    }

    /// <summary>
    /// Trigger/match history for the caller's alerts, newest first. Projects
    /// <see cref="NotificationEvent"/> rows (the persisted record of every
    /// alert match) into the <see cref="PriceAlertHistoryDto"/> the alerts
    /// page and CSV export consume. Optional <paramref name="alertId"/>
    /// narrows to a single subscription. Replaces the dead client-side stub
    /// that always returned an empty "Match History".
    /// </summary>
    [HttpGet("history")]
    public async Task<ActionResult<ApiResponse<PagedResult<PriceAlertHistoryDto>>>> History(
        [FromQuery] int? alertId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        var userId = await GetUserIdAsync();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 200);

        var query = _context.NotificationEvents
            .AsNoTracking()
            .Where(e => e.UserId == userId);
        if (alertId is > 0)
            query = query.Where(e => e.AlertSubscriptionId == alertId);

        var totalCount = await query.CountAsync(cancellationToken);

        var events = await query
            .OrderByDescending(e => e.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Resolve subscription display names for the page in one roundtrip so
        // each history row can show the alert's name rather than the raw
        // notification title.
        var subIds = events
            .Where(e => e.AlertSubscriptionId.HasValue)
            .Select(e => e.AlertSubscriptionId!.Value)
            .Distinct()
            .ToList();
        var namesById = subIds.Count == 0
            ? new Dictionary<int, string?>()
            : await _context.AlertSubscriptions
                .AsNoTracking()
                .Where(s => subIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.Name, cancellationToken);

        var items = events.Select(e => MapToHistoryDto(e, namesById)).ToList();
        return Ok(ApiResponse<PagedResult<PriceAlertHistoryDto>>.Ok(
            PagedResult<PriceAlertHistoryDto>.Create(items, totalCount, page, pageSize)));
    }

    private static PriceAlertHistoryDto MapToHistoryDto(
        NotificationEvent e,
        IReadOnlyDictionary<int, string?> namesById)
    {
        string alertName;
        if (e.AlertSubscriptionId is int sid
            && namesById.TryGetValue(sid, out var name)
            && !string.IsNullOrWhiteSpace(name))
        {
            alertName = name!;
        }
        else
        {
            alertName = string.IsNullOrWhiteSpace(e.Title) ? e.Kind.ToString() : e.Title;
        }

        var dto = new PriceAlertHistoryDto
        {
            Id = (int)e.Id,
            PriceAlertId = e.AlertSubscriptionId ?? 0,
            AlertName = alertName,
            TriggeredAt = e.CreatedAt,
            TriggerReason = MapTriggerReason(e.TriggerEventType),
            MatchingBoatCount = e.MatchCount,
            MatchingBoatIds = ParseBoatIds(e.MatchedBoatIdsJson, e.PrimaryBoatListingId),
            MatchScore = e.MatchScore,
            NotificationSent = true,
            NotificationChannels = new List<string> { "in_app" },
        };

        EnrichFromPayload(e.PayloadJson, dto);
        return dto;
    }

    /// <summary>Maps the catalog trigger type onto the reason vocabulary the SPA renders.</summary>
    private static string MapTriggerReason(CatalogEventType type) => type switch
    {
        CatalogEventType.ListingCreated => "new_listing",
        CatalogEventType.PriceChanged => "price_drop",
        CatalogEventType.DealScoreChanged => "great_deal",
        CatalogEventType.ListingRemoved => "listing_removed",
        CatalogEventType.ListingReturned => "listing_returned",
        CatalogEventType.SellerActivityDetected => "seller_activity",
        CatalogEventType.MarketSegmentAggregated => "market_trend",
        _ => "criteria_match",
    };

    private static List<int> ParseBoatIds(string? matchedBoatIdsJson, int? primaryBoatId)
    {
        if (!string.IsNullOrWhiteSpace(matchedBoatIdsJson))
        {
            try
            {
                var ids = JsonSerializer.Deserialize<List<int>>(matchedBoatIdsJson);
                if (ids is { Count: > 0 })
                    return ids;
            }
            catch (JsonException)
            {
                // Fall through to the primary-id fallback below.
            }
        }

        return primaryBoatId.HasValue ? new List<int> { primaryBoatId.Value } : new List<int>();
    }

    /// <summary>
    /// Tolerantly extracts price-drop magnitude and human-readable match
    /// reasons from the notification payload (shapes written by the alert
    /// matchers: <c>priceChange.{deltaAbs,deltaPct}</c>, <c>matchReasons</c>,
    /// <c>similarityScore</c>, <c>dealScore</c>). Any malformed payload leaves
    /// the optional fields untouched.
    /// </summary>
    private static void EnrichFromPayload(string? payloadJson, PriceAlertHistoryDto dto)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
            return;

        try
        {
            using var doc = JsonDocument.Parse(payloadJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return;

            if (root.TryGetProperty("priceChange", out var pc) && pc.ValueKind == JsonValueKind.Object)
            {
                if (pc.TryGetProperty("deltaAbs", out var da) && da.TryGetDecimal(out var deltaAbs) && deltaAbs < 0)
                    dto.PriceDropAmount = Math.Abs(deltaAbs);
                if (pc.TryGetProperty("deltaPct", out var dp) && dp.TryGetDecimal(out var deltaPct) && deltaPct < 0)
                    dto.PriceDropPercentage = Math.Abs(deltaPct);
            }

            if (root.TryGetProperty("matchReasons", out var mr) && mr.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in mr.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String)
                    {
                        var reason = item.GetString();
                        if (!string.IsNullOrWhiteSpace(reason))
                            dto.MatchReasons.Add(reason!);
                    }
                }
            }

            // Derive a fallback reason from the most informative score when the
            // matcher didn't supply explicit reasons.
            if (dto.MatchReasons.Count == 0)
            {
                if (root.TryGetProperty("dealScore", out var ds) && ds.TryGetDecimal(out var dealScore) && dealScore > 0)
                    dto.MatchReasons.Add($"Deal score: {dealScore:0}");
                else if (root.TryGetProperty("similarityScore", out var ss) && ss.TryGetDecimal(out var sim) && sim > 0)
                    dto.MatchReasons.Add($"Similarity: {sim:0.##}");
            }
        }
        catch (JsonException)
        {
            // Malformed payload — leave the optional fields as-is.
        }
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<AlertSubscriptionDto>>> Get(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = await GetUserIdAsync();
        var result = await _manager.GetAsync(userId, id, cancellationToken);
        return result is null
            ? NotFound(ApiResponse<AlertSubscriptionDto>.NotFound($"Alert subscription {id} not found."))
            : Ok(ApiResponse<AlertSubscriptionDto>.Ok(result));
    }

    [HttpPost]
    public async Task<ActionResult<ApiResponse<AlertSubscriptionDto>>> Create(
        [FromBody] CreateAlertSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        var aspNetUserId = GetRequiredCurrentUserId();
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        try
        {
            var created = await _manager.CreateAsync(userId, request, aspNetUserId, cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = created.Id }, ApiResponse<AlertSubscriptionDto>.Ok(created));
        }
        catch (JsonException ex)
        {
            _logger.LogInformation("Invalid criteria JSON on AlertSubscription create: {Error}", ex.Message);
            return BadRequest(ApiResponse<AlertSubscriptionDto>.ValidationError("Invalid criteria JSON."));
        }
        catch (InvalidOperationException ex) when (ex.Message == "pro_gate")
        {
            return StatusCode(StatusCodes.Status402PaymentRequired,
                ApiResponse<AlertSubscriptionDto>.Fail($"{request.Kind} requires a Pro subscription.", "PRO_TIER_REQUIRED"));
        }
        catch (InvalidOperationException ex) when (ex.Message == "duplicate")
        {
            return Conflict(ApiResponse<AlertSubscriptionDto>.Conflict("An equivalent subscription already exists."));
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("invalid_kind", StringComparison.Ordinal))
        {
            return BadRequest(ApiResponse<AlertSubscriptionDto>.ValidationError(ex.Message));
        }
    }

    [HttpPatch("{id:int}")]
    public async Task<ActionResult<ApiResponse<AlertSubscriptionDto>>> Update(
        int id,
        [FromBody] UpdateAlertSubscriptionRequest request,
        CancellationToken cancellationToken)
    {
        var aspNetUserId = GetRequiredCurrentUserId();
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        try
        {
            var updated = await _manager.UpdateAsync(userId, id, request, aspNetUserId, cancellationToken);
            return updated is null
                ? NotFound(ApiResponse<AlertSubscriptionDto>.NotFound($"Alert subscription {id} not found."))
                : Ok(ApiResponse<AlertSubscriptionDto>.Ok(updated));
        }
        catch (JsonException)
        {
            return BadRequest(ApiResponse<AlertSubscriptionDto>.ValidationError("Invalid criteria JSON."));
        }
        catch (InvalidOperationException ex) when (ex.Message == "duplicate")
        {
            return Conflict(ApiResponse<AlertSubscriptionDto>.Conflict("An equivalent subscription already exists."));
        }
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var aspNetUserId = GetRequiredCurrentUserId();
        var userId = await _userService.GetUserIdAsync(aspNetUserId);
        var deleted = await _manager.DeleteAsync(userId, id, aspNetUserId, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }

    [HttpPost("{id:int}/pause")]
    public async Task<ActionResult<ApiResponse<AlertSubscriptionDto>>> Pause(
        int id,
        [FromBody] PauseAlertSubscriptionRequest? request,
        CancellationToken cancellationToken)
    {
        var userId = await GetUserIdAsync();
        var paused = await _manager.PauseAsync(userId, id, request?.Until, cancellationToken);
        return paused is null
            ? NotFound(ApiResponse<AlertSubscriptionDto>.NotFound($"Alert subscription {id} not found."))
            : Ok(ApiResponse<AlertSubscriptionDto>.Ok(paused));
    }

    [HttpPost("{id:int}/resume")]
    public async Task<ActionResult<ApiResponse<AlertSubscriptionDto>>> Resume(
        int id,
        CancellationToken cancellationToken)
    {
        var userId = await GetUserIdAsync();
        var resumed = await _manager.ResumeAsync(userId, id, cancellationToken);
        return resumed is null
            ? NotFound(ApiResponse<AlertSubscriptionDto>.NotFound($"Alert subscription {id} not found."))
            : Ok(ApiResponse<AlertSubscriptionDto>.Ok(resumed));
    }
}
