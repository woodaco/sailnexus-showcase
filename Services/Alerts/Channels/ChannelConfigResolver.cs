using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Notifications;

namespace SailNexus.Services.Alerts.Channels;

/// <summary>
/// Builds <see cref="ResolvedChannelConfig"/> for a user by loading their
/// <see cref="NotificationPreferences"/> row, active devices, identity
/// email, and SMS verification state. Small per-dispatch-batch cache so
/// multiple deliveries to the same user reuse a single lookup.
/// </summary>
public interface IChannelConfigResolver
{
    Task<ResolvedChannelConfig?> GetAsync(int userId, CancellationToken cancellationToken);
    void ClearCache();
}

public sealed class ChannelConfigResolver : IChannelConfigResolver
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ChannelConfigResolver> _logger;
    private readonly Dictionary<int, ResolvedChannelConfig> _cache = new();

    // Per-process one-shot WARN tracker so we don't flood logs for the same
    // orphaned user every dispatch tick. Resets on process restart.
    private static readonly ConcurrentDictionary<int, byte> _loggedOrphanWarnings = new();

    public ChannelConfigResolver(SailboatNexusContext context, ILogger<ChannelConfigResolver> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<ResolvedChannelConfig?> GetAsync(int userId, CancellationToken cancellationToken)
    {
        if (_cache.TryGetValue(userId, out var cached)) return cached;

        var prefs = await _context.NotificationPreferences
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        // If the user has no V2 preferences yet, synthesize safe defaults —
        // inbox + daily email digest, timezone UTC, no SMS.
        prefs ??= new NotificationPreferences
        {
            UserId = userId,
            TimeZone = "UTC",
            GlobalJson = "{}",
            PerKindJson = "{}",
            QuietHoursBehavior = QuietHoursBehavior.Suppress
        };

        // Bridge from app user id (int) → ASP.NET Identity GUID (string) —
        // UserDeviceEntity and SignalR groups key on the Identity string.
        var aspNetUserId = await LookupAspNetUserIdAsync(userId, cancellationToken);

        // Load active FCM tokens for push delivery. UserDeviceEntity.UserId
        // is the Identity GUID, not the app user int.
        var devices = !string.IsNullOrEmpty(aspNetUserId)
            ? await _context.UserDevices
                .AsNoTracking()
                .Where(d => d.UserId == aspNetUserId && d.IsActive)
                .ToListAsync(cancellationToken)
            : new List<UserDeviceEntity>();

        var timeZone = ResolveTimeZoneOrUtc(prefs.TimeZone);

        var config = new ResolvedChannelConfig(
            UserId: userId,
            AspNetUserId: aspNetUserId,
            EmailAddress: prefs.Email,
            PhoneE164: prefs.PhoneE164,
            Devices: devices,
            TimeZone: timeZone,
            QuietHoursStart: prefs.QuietHoursStart,
            QuietHoursEnd: prefs.QuietHoursEnd,
            SmsOptIn: !string.IsNullOrEmpty(prefs.PhoneE164),
            SmsVerified: !string.IsNullOrEmpty(prefs.PhoneE164));

        _cache[userId] = config;
        return config;
    }

    public void ClearCache() => _cache.Clear();

    private async Task<string?> LookupAspNetUserIdAsync(int appUserId, CancellationToken cancellationToken)
    {
        // Users table bridges the app user id (int) → ASP.NET Identity GUID.
        var aspNetUserId = await _context.Users
            .AsNoTracking()
            .Where(u => u.Id == appUserId)
            .Select(u => u.AspNetUserId)
            .FirstOrDefaultAsync(cancellationToken);

        if (string.IsNullOrEmpty(aspNetUserId) && _loggedOrphanWarnings.TryAdd(appUserId, 0))
        {
            _logger.LogWarning(
                "User {UserId} has no AspNetUserId linkage — inbox/push deliveries will skip until fixed (orphaned User row?)",
                appUserId);
        }

        return aspNetUserId;
    }

    private static TimeZoneInfo ResolveTimeZoneOrUtc(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
        try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
        catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
        catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
    }
}
