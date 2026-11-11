using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Auth;

namespace SailNexus.Services.Users;

/// <inheritdoc cref="IAuthSessionTrackingService" />
public sealed class AuthSessionTrackingService : IAuthSessionTrackingService
{
    private const string CookieName = "sn_session_id";

    private readonly SailboatNexusContext _dbContext;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IConfiguration _configuration;
    private readonly IRefreshTokenStore _refreshTokenStore;
    private readonly IJwtRevocationStore _jwtRevocationStore;
    private readonly ILogger<AuthSessionTrackingService> _logger;

    public AuthSessionTrackingService(
        SailboatNexusContext dbContext,
        IHttpContextAccessor httpContextAccessor,
        IConfiguration configuration,
        IRefreshTokenStore refreshTokenStore,
        IJwtRevocationStore jwtRevocationStore,
        ILogger<AuthSessionTrackingService> logger)
    {
        _dbContext = dbContext;
        _httpContextAccessor = httpContextAccessor;
        _configuration = configuration;
        _refreshTokenStore = refreshTokenStore;
        _jwtRevocationStore = jwtRevocationStore;
        _logger = logger;
    }

    public string SessionCookieName => CookieName;

    public async Task<Guid> CaptureSessionAsync(string userId, Guid refreshTokenFamilyId, CancellationToken ct = default)
    {
        var http = RequireHttpContext();

        var ua = http.Request.Headers.UserAgent.ToString();
        var ip = http.Connection.RemoteIpAddress?.ToString();

        var refreshExpiryDays = double.TryParse(
            _configuration["Jwt:RefreshTokenExpiryDays"],
            out var d) ? d : 7;

        var session = new UserSession
        {
            UserId = userId,
            RefreshTokenFamilyId = refreshTokenFamilyId,
            UserAgent = string.IsNullOrWhiteSpace(ua) ? null : Truncate(ua, 500),
            IpAddress = string.IsNullOrWhiteSpace(ip) ? null : Truncate(ip, 45),
            DeviceInfo = Truncate(DeriveDeviceLabel(ua), 500),
            CreatedAt = DateTime.UtcNow,
            LastActivity = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(refreshExpiryDays),
            IsActive = true
        };

        _dbContext.UserSessions.Add(session);
        await _dbContext.SaveChangesAsync(ct);

        WriteSessionCookie(http, session.Id, session.ExpiresAt);
        return session.Id;
    }

    public async Task TouchOrCaptureSessionAsync(string userId, Guid refreshTokenFamilyId, CancellationToken ct = default)
    {
        var http = RequireHttpContext();

        var existing = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.UserId == userId && s.RefreshTokenFamilyId == refreshTokenFamilyId && s.IsActive, ct);
        if (existing != null)
        {
            existing.LastActivity = DateTime.UtcNow;
            var ip = http.Connection.RemoteIpAddress?.ToString();
            if (!string.IsNullOrWhiteSpace(ip))
            {
                existing.IpAddress = Truncate(ip, 45);
            }
            await _dbContext.SaveChangesAsync(ct);
            if (TryReadCurrentSessionIdFrom(http) != existing.Id)
            {
                WriteSessionCookie(http, existing.Id, existing.ExpiresAt);
            }
            return;
        }
        await CaptureSessionAsync(userId, refreshTokenFamilyId, ct);
    }

    public async Task EndSessionAsync(string userId, Guid sessionId, string reason, CancellationToken ct = default)
    {
        var rows = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.RefreshTokenFamilyId == sessionId && s.IsActive)
            .ToListAsync(ct);
        foreach (var row in rows)
        {
            row.IsActive = false;
        }

        await RevokeFamilyAndSidAsync(sessionId, reason, ct);
        if (rows.Count > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        var http = _httpContextAccessor.HttpContext;
        if (http != null && rows.Any(r => r.Id == TryReadCurrentSessionIdFrom(http)))
        {
            http.Response.Cookies.Delete(CookieName, new CookieOptions { Path = "/" });
        }
    }

    public async Task<SessionRevokeOutcome> RevokeSessionAsync(string userId, Guid sessionRowId, string reason, CancellationToken ct = default)
    {
        var row = await _dbContext.UserSessions
            .FirstOrDefaultAsync(s => s.Id == sessionRowId && s.UserId == userId, ct);
        if (row == null)
        {
            return SessionRevokeOutcome.NotFound;
        }

        var wasActive = row.IsActive;
        await RevokeRowAsync(row, reason, ct);
        await _dbContext.SaveChangesAsync(ct);
        return wasActive ? SessionRevokeOutcome.Revoked : SessionRevokeOutcome.AlreadyRevoked;
    }

    public async Task<int> RevokeOtherSessionsAsync(string userId, Guid? currentSessionId, Guid? currentRowId, DateTime? callerIssuedAtUtc, string reason, CancellationToken ct = default)
    {
        var rows = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync(ct);

        // The caller's session: its sid, or else the family of the row its cookie names.
        var keepFamily = currentSessionId
            ?? (currentRowId.HasValue ? rows.FirstOrDefault(r => r.Id == currentRowId.Value)?.RefreshTokenFamilyId : null);

        bool IsCurrent(UserSession row) => currentSessionId.HasValue
            ? row.RefreshTokenFamilyId == currentSessionId.Value
            : currentRowId.HasValue && row.Id == currentRowId.Value;

        // An access token minted before S18 has no sid, so no sid revocation reaches it. A cutoff
        // one whole second before the caller's own iat (the middleware rejects iat <= cutoff, in
        // unix seconds) kills every such token issued before the caller's, and can never touch the
        // caller's current or later tokens. Tokens other sessions mint after the caller's are
        // killed by their revoked sid instead (FIND-079), so the cutoff only adds coverage.
        DateTime? cutoff = callerIssuedAtUtc is { } iat
            ? DateTimeOffset.FromUnixTimeSeconds(new DateTimeOffset(DateTime.SpecifyKind(iat, DateTimeKind.Utc)).ToUnixTimeSeconds() - 1).UtcDateTime
            : null;

        // Without a known caller session the caller's own family cannot be told apart from the
        // others by id, so only families whose live refresh token is older than the cutoff are
        // swept — the caller's was issued with (or after) its access token. A sid-less caller
        // therefore cannot reach a legacy session refreshed after its own token; that window
        // closes as soon as the caller refreshes into a sid-bearing token.
        var revoked = await RevokeRowsAndFamiliesAsync(
            userId,
            rows.Where(r => !IsCurrent(r)).ToList(),
            keepFamily,
            sweepFamilies: keepFamily.HasValue || cutoff.HasValue,
            sweepIssuedAtOrBefore: keepFamily.HasValue ? null : cutoff,
            reason,
            ct);

        if (cutoff is { } c)
        {
            await _jwtRevocationStore.RevokeAllForUserAsync(userId, c, reason, ct);
        }
        else
        {
            _logger.LogWarning(
                "Sign-out-others for user {UserId}: caller token has no iat, so sid-less tokens of other sessions are not cut off",
                userId);
        }

        return revoked;
    }

    public async Task<int> RevokeAllSessionsAsync(string userId, string reason, CancellationToken ct = default)
    {
        var rows = await _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync(ct);
        return await RevokeRowsAndFamiliesAsync(userId, rows, keepFamily: null, sweepFamilies: true, sweepIssuedAtOrBefore: null, reason, ct);
    }

    /// <summary>
    /// S19: revokes <paramref name="rows"/> (row, family, sid) and, when <paramref name="sweepFamilies"/>
    /// is set, every other live refresh family of the user except <paramref name="keepFamily"/>
    /// (only those whose live token was issued at or before <paramref name="sweepIssuedAtOrBefore"/>
    /// when that is given) — a
    /// session whose row was never written (the row is bookkeeping) still has a family and a sid,
    /// and it must die too. Returns the number of sessions revoked.
    /// </summary>
    private async Task<int> RevokeRowsAndFamiliesAsync(
        string userId,
        IReadOnlyList<UserSession> rows,
        Guid? keepFamily,
        bool sweepFamilies,
        DateTime? sweepIssuedAtOrBefore,
        string reason,
        CancellationToken ct)
    {
        var done = new HashSet<Guid>();
        foreach (var row in rows)
        {
            await RevokeRowAsync(row, reason, ct);
            if (row.RefreshTokenFamilyId is { } familyId)
            {
                done.Add(familyId);
            }
        }
        var revoked = rows.Count;

        if (rows.Count > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        if (sweepFamilies)
        {
            foreach (var familyId in await _refreshTokenStore.GetActiveFamilyIdsAsync(userId, sweepIssuedAtOrBefore, ct))
            {
                if (familyId == keepFamily || !done.Add(familyId))
                {
                    continue;
                }
                await RevokeFamilyAndSidAsync(familyId, reason, ct);
                revoked++;
            }
        }
        return revoked;
    }

    /// <summary>
    /// Flags the row inactive and, when it is linked to a family, revokes that family's refresh
    /// tokens and its sid. A pre-S18 row has no family: its tokens cannot be told apart from the
    /// user's other sessions, so only the row is flipped (those tokens age out on their own).
    /// </summary>
    private async Task RevokeRowAsync(UserSession row, string reason, CancellationToken ct)
    {
        row.IsActive = false;
        if (row.RefreshTokenFamilyId is { } familyId)
        {
            await RevokeFamilyAndSidAsync(familyId, reason, ct);
        }
        else
        {
            _logger.LogWarning(
                "Session row {SessionRowId} of user {UserId} predates session families; only the row is revoked",
                row.Id, row.UserId);
        }
    }

    private async Task RevokeFamilyAndSidAsync(Guid familyId, string reason, CancellationToken ct)
    {
        // The sid first: it is what stops the live access tokens.
        await _jwtRevocationStore.RevokeSessionAsync(familyId, reason, ct);
        var n = await _refreshTokenStore.RevokeFamilyAsync(familyId, reason, ct);
        _logger.LogInformation(
            "Session {SessionId} revoked (reason={Reason}, refreshTokensRevoked={Count})", familyId, reason, n);
    }

    public Guid? TryReadCurrentSessionId()
    {
        var http = _httpContextAccessor.HttpContext;
        return http == null ? null : TryReadCurrentSessionIdFrom(http);
    }

    public string DeriveDeviceLabel(string? ua)
    {
        if (string.IsNullOrWhiteSpace(ua)) return "Unknown device";

        string browser =
            ua.Contains("Edg/", StringComparison.OrdinalIgnoreCase) ? "Edge" :
            ua.Contains("OPR/", StringComparison.OrdinalIgnoreCase) || ua.Contains("Opera", StringComparison.OrdinalIgnoreCase) ? "Opera" :
            ua.Contains("Chrome/", StringComparison.OrdinalIgnoreCase) ? "Chrome" :
            ua.Contains("Firefox/", StringComparison.OrdinalIgnoreCase) ? "Firefox" :
            ua.Contains("Safari/", StringComparison.OrdinalIgnoreCase) ? "Safari" :
            "Browser";

        string os =
            ua.Contains("Windows", StringComparison.OrdinalIgnoreCase) ? "Windows" :
            ua.Contains("Mac OS X", StringComparison.OrdinalIgnoreCase) || ua.Contains("Macintosh", StringComparison.OrdinalIgnoreCase) ? "macOS" :
            ua.Contains("Android", StringComparison.OrdinalIgnoreCase) ? "Android" :
            ua.Contains("iPhone", StringComparison.OrdinalIgnoreCase) ? "iPhone" :
            ua.Contains("iPad", StringComparison.OrdinalIgnoreCase) ? "iPad" :
            ua.Contains("Linux", StringComparison.OrdinalIgnoreCase) ? "Linux" :
            "Unknown OS";

        return $"{browser} on {os}";
    }

    private static Guid? TryReadCurrentSessionIdFrom(HttpContext http)
    {
        if (http.Request.Cookies.TryGetValue(CookieName, out var raw)
            && Guid.TryParse(raw, out var id))
        {
            return id;
        }
        return null;
    }

    private static void WriteSessionCookie(HttpContext http, Guid sessionId, DateTime expiresAt)
    {
        http.Response.Cookies.Append(CookieName, sessionId.ToString(), new CookieOptions
        {
            HttpOnly = false, // readable by client so the SPA can mark its own row in the list
            Secure = http.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt,
            Path = "/"
        });
    }

    private static string Truncate(string? s, int max)
    {
        if (string.IsNullOrEmpty(s)) return string.Empty;
        return s.Length <= max ? s : s.Substring(0, max);
    }

    private HttpContext RequireHttpContext()
        => _httpContextAccessor.HttpContext
            ?? throw new InvalidOperationException(
                "AuthSessionTrackingService requires an active HttpContext; cannot capture session outside a request.");
}
