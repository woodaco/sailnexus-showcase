using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Journey;
using SailNexus.Services.Journey;

namespace SailNexus.Controllers.Journey;

/// <summary>
/// Public-sharing endpoints for The Voyage. The POST requires auth; the GET
/// is anonymous so users can paste the URL anywhere.
///
/// <para>
/// Tokens are opaque 48-char hex strings generated server-side from 24 bytes
/// of <see cref="System.Security.Cryptography.RandomNumberGenerator"/> output
/// (~192 bits of entropy). They are NOT HMAC-signed — the authorization
/// model is "knowledge of an unguessable random secret stored as a database
/// row". Public GET hits look up the row by token and 404 if either the row
/// is missing (revoked) or <c>ExpiresAt</c> is past. This matches the
/// invariants <c>JourneySnapshotManager.GetByTokenAsync</c> enforces.
/// </para>
/// </summary>
[ApiController]
[Route("api/journey")]
[Authorize]
public class JourneyShareController : ApiControllerBase
{
    private readonly IJourneySnapshotManager _snapshots;
    private readonly ILogger<JourneyShareController> _logger;

    public JourneyShareController(
        IJourneySnapshotManager snapshots,
        ILogger<JourneyShareController> logger)
    {
        _snapshots = snapshots;
        _logger = logger;
    }

    public class CreateShareRequest
    {
        /// <summary>Optional display name to attach to the public snapshot.</summary>
        public string? DisplayName { get; set; }
    }

    [HttpPost("share")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<VoyageShareResponse>>> CreateShare(
        [FromBody] CreateShareRequest request,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var resp = await _snapshots.CreateAsync(aspNetUserId, request?.DisplayName, ct);
            return Ok(ApiResponse<VoyageShareResponse>.Ok(resp));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<VoyageShareResponse>.Fail("Authentication required"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create voyage snapshot");
            return StatusCode(500, ApiResponse<VoyageShareResponse>.Fail("Unable to share voyage right now"));
        }
    }

    [HttpDelete("share/{token}")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<bool>>> Revoke(
        string token,
        CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = GetRequiredCurrentUserId();
            var ok = await _snapshots.RevokeAsync(aspNetUserId, token, ct);
            return Ok(ApiResponse<bool>.Ok(ok));
        }
        catch (UnauthorizedAccessException)
        {
            return Unauthorized(ApiResponse<bool>.Fail("Authentication required"));
        }
    }

    [HttpGet("public/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<VoyageSnapshotPayload>>> GetPublic(
        string token,
        CancellationToken ct = default)
    {
        var payload = await _snapshots.GetByTokenAsync(token, ct);
        if (payload is null)
        {
            return NotFound(ApiResponse<VoyageSnapshotPayload>.Fail("Snapshot not found or expired"));
        }
        return Ok(ApiResponse<VoyageSnapshotPayload>.Ok(payload));
    }
}
