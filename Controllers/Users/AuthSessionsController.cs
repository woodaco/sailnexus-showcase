using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Active sessions / device management (T-0132). Lists every active
/// <c>UserSession</c> row for the calling user (with the caller's own
/// row flagged by the token's <c>sid</c>, or else the <c>sn_session_id</c>
/// cookie), and lets them revoke either a single session or every-other
/// session. S18: a revoke is real — the session's refresh family and its
/// sid are revoked, so the device's refresh fails and its access token is 401. Login + refresh-token
/// session bookkeeping (the write side) lives in <see cref="AuthController"/>
/// and is funneled through the shared <see cref="IAuthSessionTrackingService"/>;
/// this controller is the read + revoke surface.
/// </summary>
[ApiController]
[Route("api/auth/sessions")]
[Authorize]
public class AuthSessionsController : ControllerBase
{
    private readonly SailboatNexusContext _dbContext;
    private readonly IAuthSessionTrackingService _sessionTracking;
    private readonly ILogger<AuthSessionsController> _logger;

    public AuthSessionsController(
        SailboatNexusContext dbContext,
        IAuthSessionTrackingService sessionTracking,
        ILogger<AuthSessionsController> logger)
    {
        _dbContext = dbContext;
        _sessionTracking = sessionTracking;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<SessionInfoDto>>>> GetSessions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        if (page < 1) page = 1;
        if (pageSize < 1 || pageSize > 200) pageSize = 50;

        var currentSessionId = SessionClaims.GetSessionId(User);
        var currentRowId = _sessionTracking.TryReadCurrentSessionId();

        var baseQuery = _dbContext.UserSessions
            .Where(s => s.UserId == userId && s.IsActive);

        var total = await baseQuery.CountAsync();

        var rows = await baseQuery
            .OrderByDescending(s => s.LastActivity)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.RefreshTokenFamilyId,
                s.UserAgent,
                s.IpAddress,
                s.DeviceInfo,
                s.Location,
                s.CreatedAt,
                s.LastActivity,
                s.ExpiresAt
            })
            .ToListAsync();

        var items = rows.Select(s => new SessionInfoDto
        {
            Id = s.Id,
            DeviceLabel = !string.IsNullOrWhiteSpace(s.DeviceInfo)
                ? s.DeviceInfo!
                : _sessionTracking.DeriveDeviceLabel(s.UserAgent),
            UserAgent = s.UserAgent,
            IpAddress = s.IpAddress,
            Location = s.Location,
            CreatedAt = s.CreatedAt,
            LastActivity = s.LastActivity,
            ExpiresAt = s.ExpiresAt,
            IsCurrent = currentSessionId.HasValue
                ? s.RefreshTokenFamilyId == currentSessionId.Value
                : currentRowId.HasValue && currentRowId.Value == s.Id
        }).ToList();

        var paged = PagedResult<SessionInfoDto>.Create(items, total, page, pageSize);

        return Ok(ApiResponse<PagedResult<SessionInfoDto>>.Ok(paged, "Sessions retrieved"));
    }

    [HttpDelete("{tokenId:guid}")]
    public async Task<ActionResult<ApiResponse<object>>> RevokeSession(Guid tokenId)
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var outcome = await _sessionTracking.RevokeSessionAsync(userId, tokenId, "session_revoked", HttpContext.RequestAborted);
        switch (outcome)
        {
            case SessionRevokeOutcome.NotFound:
                // Unknown id and another user's id answer the same 404 (X6).
                return NotFound(ApiResponse<object>.Fail("Session not found", "NOT_FOUND"));
            case SessionRevokeOutcome.AlreadyRevoked:
                return Ok(ApiResponse<object>.Ok(new { alreadyRevoked = true }, "Session already revoked"));
            default:
                _logger.LogInformation("User {UserId} revoked session {SessionId}", userId, tokenId);
                return Ok(ApiResponse<object>.Ok(new { revoked = true }, "Session revoked"));
        }
    }

    [HttpDelete]
    public async Task<ActionResult<ApiResponse<object>>> RevokeAllSessions()
    {
        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized();
        }

        var revokedCount = await _sessionTracking.RevokeOtherSessionsAsync(
            userId,
            SessionClaims.GetSessionId(User),
            _sessionTracking.TryReadCurrentSessionId(),
            SessionClaims.GetIssuedAtUtc(User),
            "sessions_bulk_revoked",
            HttpContext.RequestAborted);

        _logger.LogInformation("User {UserId} bulk-revoked {Count} sessions", userId, revokedCount);
        return Ok(ApiResponse<object>.Ok(new { revokedCount }, "Other sessions revoked"));
    }
}
