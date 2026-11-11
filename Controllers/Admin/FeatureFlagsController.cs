using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.FeatureFlags;
using SailNexus.Services.FeatureFlags;

namespace SailNexus.Controllers.Admin;

[ApiController]
[Route("api/admin/feature-flags")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class FeatureFlagsController : ControllerBase
{
    private readonly IFeatureFlagService _flags;
    private readonly ILogger<FeatureFlagsController> _logger;

    public FeatureFlagsController(
        IFeatureFlagService flags,
        ILogger<FeatureFlagsController> logger)
    {
        _flags = flags;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FeatureFlagSnapshot>>>> List(CancellationToken ct)
    {
        var all = await _flags.GetAllAsync(ct);
        return Ok(ApiResponse<IReadOnlyList<FeatureFlagSnapshot>>.Ok(all, "Feature flags retrieved"));
    }

    [HttpGet("{name}")]
    public async Task<ActionResult<ApiResponse<FeatureFlagSnapshot>>> GetOne(string name, CancellationToken ct)
    {
        if (!FeatureFlagRegistry.TryGet(name, out var def))
            return NotFound(ApiResponse<FeatureFlagSnapshot>.Fail($"Unknown feature flag: {name}", "INVALID_FLAG"));

        var snap = await _flags.GetAsync(def.Key, ct);
        return Ok(ApiResponse<FeatureFlagSnapshot>.Ok(snap));
    }

    [HttpPut("{name}")]
    public async Task<ActionResult<ApiResponse<FeatureFlagSnapshot>>> Set(
        string name,
        [FromBody] SetFeatureFlagRequest body,
        CancellationToken ct)
    {
        if (!FeatureFlagRegistry.TryGet(name, out var def))
            return NotFound(ApiResponse<FeatureFlagSnapshot>.Fail($"Unknown feature flag: {name}", "INVALID_FLAG"));

        try
        {
            var (userId, userName) = ResolveCaller();
            var snap = await _flags.SetAsync(def.Key, body.Value, userId, userName, body.Reason, ct);
            return Ok(ApiResponse<FeatureFlagSnapshot>.Ok(snap, "Feature flag updated"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<FeatureFlagSnapshot>.Fail(ex.Message, "INVALID_VALUE"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting feature flag {Flag}", name);
            return StatusCode(500, ApiResponse<FeatureFlagSnapshot>.Fail("Error setting feature flag", "UPDATE_ERROR"));
        }
    }

    [HttpDelete("{name}")]
    public async Task<ActionResult<ApiResponse<FeatureFlagSnapshot>>> Reset(
        string name,
        [FromBody] ResetFeatureFlagRequest? body,
        CancellationToken ct)
    {
        if (!FeatureFlagRegistry.TryGet(name, out var def))
            return NotFound(ApiResponse<FeatureFlagSnapshot>.Fail($"Unknown feature flag: {name}", "INVALID_FLAG"));

        try
        {
            var (userId, userName) = ResolveCaller();
            var snap = await _flags.ResetAsync(def.Key, userId, userName, body?.Reason, ct);
            return Ok(ApiResponse<FeatureFlagSnapshot>.Ok(snap, "Feature flag reset to default"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting feature flag {Flag}", name);
            return StatusCode(500, ApiResponse<FeatureFlagSnapshot>.Fail("Error resetting feature flag", "RESET_ERROR"));
        }
    }

    [HttpGet("{name}/history")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FeatureFlagAuditEntryDto>>>> History(
        string name,
        [FromQuery] int skip = 0,
        [FromQuery] int take = 50,
        CancellationToken ct = default)
    {
        if (!FeatureFlagRegistry.TryGet(name, out var def))
            return NotFound(ApiResponse<IReadOnlyList<FeatureFlagAuditEntryDto>>.Fail($"Unknown feature flag: {name}", "INVALID_FLAG"));

        var entries = await _flags.GetHistoryAsync(def.Key, skip, take, ct);
        return Ok(ApiResponse<IReadOnlyList<FeatureFlagAuditEntryDto>>.Ok(entries));
    }

    [HttpGet("audit")]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<FeatureFlagAuditEntryDto>>>> Audit(
        [FromQuery] int skip = 0,
        [FromQuery] int take = 100,
        CancellationToken ct = default)
    {
        var entries = await _flags.GetHistoryAsync(null, skip, take, ct);
        return Ok(ApiResponse<IReadOnlyList<FeatureFlagAuditEntryDto>>.Ok(entries));
    }

    private (string? UserId, string? UserName) ResolveCaller()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userName = User.Identity?.Name
            ?? User.FindFirstValue(ClaimTypes.Name)
            ?? User.FindFirstValue(ClaimTypes.Email);
        return (userId, userName);
    }
}
