using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SailNexus.Models.Alerts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Models.Notifications;

namespace SailNexus.Controllers.Notifications;

/// <summary>
/// Canonical HTTP surface for per-user notification preferences. Backs
/// the <c>NotificationPreferencesDto</c> the frontend store reads/writes
/// against. Persists into the <see cref="NotificationPreferences"/> row,
/// folding the channel-enabled flags through the <see cref="PreferenceBlock"/>
/// JSON used by the preference resolver pipeline.
/// </summary>
[ApiController]
[Route("api/notifications/preferences")]
[Authorize]
public class NotificationPreferencesController : ApiControllerBase
{
    private readonly SailboatNexusContext _db;
    private readonly SailNexus.Managers.Abstract.Boats.IBoatListingFavoritesManager _favorites;
    private readonly ILogger<NotificationPreferencesController> _logger;

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
    };

    public NotificationPreferencesController(
        SailboatNexusContext db,
        SailNexus.Managers.Abstract.Boats.IBoatListingFavoritesManager favorites,
        ILogger<NotificationPreferencesController> logger)
    {
        _db = db;
        _favorites = favorites;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<NotificationPreferencesDto>>> Get(CancellationToken ct)
    {
        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<NotificationPreferencesDto>.Unauthorized());

        var prefs = await _db.NotificationPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId.Value, ct);

        return Ok(ApiResponse<NotificationPreferencesDto>.Ok(ToDto(prefs, userId.Value)));
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<NotificationPreferencesDto>>> Put(
        [FromBody] UpdateNotificationPreferencesRequest request,
        CancellationToken ct)
    {
        if (request is null)
            return BadRequest(ApiResponse<NotificationPreferencesDto>.BadRequest("Request body is required."));

        var userId = await ResolveBusinessUserIdAsync(ct);
        if (userId is null) return Unauthorized(ApiResponse<NotificationPreferencesDto>.Unauthorized());

        var prefs = await _db.NotificationPreferences
            .FirstOrDefaultAsync(p => p.UserId == userId.Value, ct);

        var inserting = prefs is null;
        prefs ??= new NotificationPreferences
        {
            UserId = userId.Value,
            TimeZone = "UTC",
            GlobalJson = "{}",
            PerKindJson = "{}",
            QuietHoursBehavior = QuietHoursBehavior.Suppress,
        };

        ApplyRequest(prefs, request);
        prefs.UpdatedAt = DateTime.UtcNow;

        if (inserting)
        {
            _db.NotificationPreferences.Add(prefs);
        }

        await _db.SaveChangesAsync(ct);

        _logger.LogInformation(
            "Updated notification preferences for user {UserId} (inserted={Inserted})",
            userId.Value,
            inserting);

        // Enabling auto-watch retroactively watches the user's whole library so
        // the toggle isn't just forward-looking. Idempotent (skips boats already
        // watched) and best-effort — a backfill failure must not fail the save.
        if (request.AutoWatchFavorites == true)
        {
            var aspNetUserId = GetCurrentUserId();
            if (!string.IsNullOrEmpty(aspNetUserId))
            {
                try
                {
                    var backfilled = await _favorites.BackfillAutoWatchAlertsAsync(aspNetUserId, ct);
                    if (backfilled > 0)
                    {
                        _logger.LogInformation(
                            "Backfilled {Count} auto-watch alerts for user {UserId} after enabling auto-watch",
                            backfilled, userId.Value);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex,
                        "Auto-watch backfill failed for user {UserId} — preference was still saved",
                        userId.Value);
                }
            }
        }

        return Ok(ApiResponse<NotificationPreferencesDto>.Ok(ToDto(prefs, userId.Value)));
    }

    private static void ApplyRequest(NotificationPreferences prefs, UpdateNotificationPreferencesRequest req)
    {
        var block = ParseGlobalBlock(prefs.GlobalJson);
        block.Channels ??= new ChannelsBlock();

        if (req.EmailEnabled.HasValue)
        {
            block.Channels.Email ??= new EmailChannelBlock();
            block.Channels.Email.Enabled = req.EmailEnabled.Value;
        }

        if (req.PushEnabled.HasValue)
        {
            block.Channels.Push ??= new PushChannelBlock();
            block.Channels.Push.Enabled = req.PushEnabled.Value;
        }

        if (req.SmsEnabled.HasValue)
        {
            block.Channels.Sms ??= new SmsChannelBlock();
            block.Channels.Sms.Enabled = req.SmsEnabled.Value;
        }

        if (req.Frequency.HasValue)
        {
            var digest = MapFrequency(req.Frequency.Value);
            block.Channels.Email ??= new EmailChannelBlock();
            block.Channels.Email.DigestMode = digest;
            block.Channels.Push ??= new PushChannelBlock();
            block.Channels.Push.DigestMode = digest;
        }

        if (TryParseEmailDigestFrequency(req.EmailDigestFrequency, out var topLevelDigest))
        {
            block.Channels.Email ??= new EmailChannelBlock();
            block.Channels.Email.DigestMode = topLevelDigest;

            ApplyEmailDigestAcrossAllKinds(prefs, topLevelDigest);
        }

        prefs.GlobalJson = JsonSerializer.Serialize(block, JsonOpts);

        if (req.QuietHoursStart.HasValue) prefs.QuietHoursStart = req.QuietHoursStart.Value;
        if (req.QuietHoursEnd.HasValue) prefs.QuietHoursEnd = req.QuietHoursEnd.Value;
        if (!string.IsNullOrWhiteSpace(req.TimeZone)) prefs.TimeZone = req.TimeZone;
        if (req.Email is not null) prefs.Email = string.IsNullOrWhiteSpace(req.Email) ? null : req.Email;
        if (req.PhoneNumber is not null) prefs.PhoneE164 = string.IsNullOrWhiteSpace(req.PhoneNumber) ? null : req.PhoneNumber;
        if (req.AutoWatchFavorites.HasValue) prefs.AutoWatchFavorites = req.AutoWatchFavorites.Value;
        if (req.AutoAlertFavoriteModels.HasValue) prefs.AutoAlertFavoriteModels = req.AutoAlertFavoriteModels.Value;

        // Category toggles gate DELIVERY: turning one off writes an all-channels-
        // disabled per-kind override for the mapped AlertSubscriptionKind(s), which
        // the PreferenceResolver collapses to AllSuppressed so the dispatcher creates
        // a Suppressed delivery (no send). Turning it back on clears the channel
        // Enabled flags (inherit global) while preserving any per-kind digest setting.
        ApplyCategoryGate(prefs, req.PriceAlertsEnabled, CategoryKinds["priceAlerts"]);
        ApplyCategoryGate(prefs, req.NewListingsEnabled, CategoryKinds["newListings"]);
        ApplyCategoryGate(prefs, req.MarketTrendsEnabled, CategoryKinds["marketUpdates"]);
    }

    /// <summary>
    /// User-facing notification categories → the alert kinds they silence when
    /// turned off. System/security notifications are intentionally absent (never
    /// silenced). Marketing emails are a separate opt-out (marketing email path),
    /// not an alert kind, so they're not gated here.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, AlertSubscriptionKind[]> CategoryKinds =
        new Dictionary<string, AlertSubscriptionKind[]>
        {
            ["priceAlerts"] = new[] { AlertSubscriptionKind.BoatWatch, AlertSubscriptionKind.DealWatch },
            ["newListings"] = new[] { AlertSubscriptionKind.SavedSearchWatch, AlertSubscriptionKind.SimilarBoatWatch },
            ["marketUpdates"] = new[] { AlertSubscriptionKind.MarketWatch },
        };

    private static Dictionary<string, PreferenceBlock> ParsePerKind(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new Dictionary<string, PreferenceBlock>();
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, PreferenceBlock>>(json, JsonOpts)
                ?? new Dictionary<string, PreferenceBlock>();
        }
        catch (JsonException)
        {
            return new Dictionary<string, PreferenceBlock>();
        }
    }

    private static void ApplyCategoryGate(NotificationPreferences prefs, bool? enabled, AlertSubscriptionKind[] kinds)
    {
        if (!enabled.HasValue) return;

        var map = ParsePerKind(prefs.PerKindJson);
        // OFF → explicit false (suppress); ON → null (inherit the global channel
        // setting). Only the Enabled flags are touched so DigestMode survives.
        bool? value = enabled.Value ? (bool?)null : false;

        foreach (var kind in kinds)
        {
            var key = ((byte)kind).ToString();
            if (!map.TryGetValue(key, out var b) || b is null) b = new PreferenceBlock();
            b.Channels ??= new ChannelsBlock();
            b.Channels.Inbox ??= new InboxChannelBlock();
            b.Channels.Email ??= new EmailChannelBlock();
            b.Channels.Push ??= new PushChannelBlock();
            b.Channels.Sms ??= new SmsChannelBlock();
            b.Channels.Inbox.Enabled = value;
            b.Channels.Email.Enabled = value;
            b.Channels.Push.Enabled = value;
            b.Channels.Sms.Enabled = value;
            map[key] = b;
        }

        prefs.PerKindJson = JsonSerializer.Serialize(map, JsonOpts);
    }

    /// <summary>A category is "on" unless every mapped kind is fully suppressed.</summary>
    private static bool CategoryEnabled(Dictionary<string, PreferenceBlock> perKind, AlertSubscriptionKind[] kinds)
    {
        foreach (var kind in kinds)
        {
            var key = ((byte)kind).ToString();
            // A kind counts as suppressed only when its per-kind override exists and
            // explicitly disables the inbox channel (the always-on floor).
            var suppressed = perKind.TryGetValue(key, out var b)
                && b?.Channels?.Inbox?.Enabled == false;
            if (!suppressed) return true; // at least one mapped kind still delivers
        }
        return false;
    }

    private static NotificationPreferencesDto ToDto(NotificationPreferences? prefs, int userId)
    {
        var dto = new NotificationPreferencesDto
        {
            UserId = userId.ToString(),
        };

        if (prefs is null) return dto;

        dto.QuietHoursStart = prefs.QuietHoursStart;
        dto.QuietHoursEnd = prefs.QuietHoursEnd;
        dto.TimeZone = prefs.TimeZone;
        dto.Email = prefs.Email;
        dto.PhoneNumber = prefs.PhoneE164;
        dto.AutoWatchFavorites = prefs.AutoWatchFavorites;
        dto.AutoAlertFavoriteModels = prefs.AutoAlertFavoriteModels;

        var block = ParseGlobalBlock(prefs.GlobalJson);
        if (block.Channels?.Email?.Enabled is { } emailOn) dto.EmailEnabled = emailOn;
        if (block.Channels?.Push?.Enabled is { } pushOn) dto.PushEnabled = pushOn;
        if (block.Channels?.Sms?.Enabled is { } smsOn) dto.SmsEnabled = smsOn;
        if (block.Channels?.Inbox?.Enabled is { } inboxOn) dto.InAppEnabled = inboxOn;

        // Category toggles derived from the per-kind suppression overrides.
        var perKind = ParsePerKind(prefs.PerKindJson);
        dto.PriceAlerts = CategoryEnabled(perKind, CategoryKinds["priceAlerts"]);
        dto.NewListings = CategoryEnabled(perKind, CategoryKinds["newListings"]);
        dto.MarketUpdates = CategoryEnabled(perKind, CategoryKinds["marketUpdates"]);

        if (block.Channels?.Email?.DigestMode is { } emailFreq)
        {
            dto.EmailFrequency = emailFreq.ToString().ToLowerInvariant();
            dto.EmailDigestFrequency = SerializeEmailDigestFrequency(emailFreq);
        }
        if (block.Channels?.Push?.DigestMode is { } pushFreq)
            dto.PushFrequency = pushFreq.ToString().ToLowerInvariant();

        return dto;
    }

    /// <summary>
    /// Parse the top-level <c>emailDigestFrequency</c> string into the
    /// <see cref="DigestFrequency"/> enum. Only the three user-facing options
    /// are accepted ("immediate" | "daily" | "weekly"); any other value
    /// (including null/empty) leaves the preference untouched.
    /// </summary>
    private static bool TryParseEmailDigestFrequency(string? raw, out DigestFrequency digest)
    {
        digest = DigestFrequency.Instant;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        switch (raw.Trim().ToLowerInvariant())
        {
            case "immediate":
            case "instant":
                digest = DigestFrequency.Instant;
                return true;
            case "daily":
                digest = DigestFrequency.Daily;
                return true;
            case "weekly":
                digest = DigestFrequency.Weekly;
                return true;
            default:
                return false;
        }
    }

    private static string SerializeEmailDigestFrequency(DigestFrequency digest) => digest switch
    {
        DigestFrequency.Daily => "daily",
        DigestFrequency.Weekly => "weekly",
        _ => "immediate",
    };

    /// <summary>
    /// Apply the user's top-level email digest choice to every existing
    /// per-kind override AND to every user-creatable
    /// <see cref="AlertSubscriptionKind"/>, so the preference is uniform
    /// regardless of prior tweaks. System-kind overrides are skipped — those
    /// are operational notifications, not user-tunable alert digests.
    /// </summary>
    private static void ApplyEmailDigestAcrossAllKinds(NotificationPreferences prefs, DigestFrequency digest)
    {
        Dictionary<string, PreferenceBlock> map;
        try
        {
            map = string.IsNullOrWhiteSpace(prefs.PerKindJson)
                ? new Dictionary<string, PreferenceBlock>()
                : JsonSerializer.Deserialize<Dictionary<string, PreferenceBlock>>(prefs.PerKindJson, JsonOpts)
                    ?? new Dictionary<string, PreferenceBlock>();
        }
        catch (JsonException)
        {
            map = new Dictionary<string, PreferenceBlock>();
        }

        foreach (AlertSubscriptionKind kind in Enum.GetValues<AlertSubscriptionKind>())
        {
            if (kind == AlertSubscriptionKind.System) continue;
            var key = ((byte)kind).ToString();
            if (!map.TryGetValue(key, out var kindBlock) || kindBlock is null)
            {
                kindBlock = new PreferenceBlock();
                map[key] = kindBlock;
            }
            kindBlock.Channels ??= new ChannelsBlock();
            kindBlock.Channels.Email ??= new EmailChannelBlock();
            kindBlock.Channels.Email.DigestMode = digest;
        }

        prefs.PerKindJson = JsonSerializer.Serialize(map, JsonOpts);
    }

    private static PreferenceBlock ParseGlobalBlock(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new PreferenceBlock();
        try
        {
            return JsonSerializer.Deserialize<PreferenceBlock>(json, JsonOpts) ?? new PreferenceBlock();
        }
        catch (JsonException)
        {
            return new PreferenceBlock();
        }
    }

    private static DigestFrequency MapFrequency(NotificationFrequency frequency) => frequency switch
    {
        NotificationFrequency.Immediate => DigestFrequency.Instant,
        NotificationFrequency.Hourly => DigestFrequency.Hourly,
        NotificationFrequency.Daily => DigestFrequency.Daily,
        NotificationFrequency.Weekly => DigestFrequency.Weekly,
        _ => DigestFrequency.Instant,
    };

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
