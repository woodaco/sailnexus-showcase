using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Admin;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Aggregate health surface for the admin dashboard HUD (plan §8.1, §9.2).
/// Returns five pills — scrapers / enrichment / LLM / database / queues —
/// each with state, message, and a deep-link URL. Polled every few seconds
/// by the dashboard, so the manager keeps every probe under a tight timeout.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/health")]
[Produces("application/json")]
public sealed class AdminHealthController : ControllerBase
{
    private readonly IAdminHealthManager _adminHealthManager;

    public AdminHealthController(IAdminHealthManager adminHealthManager)
    {
        _adminHealthManager = adminHealthManager ?? throw new ArgumentNullException(nameof(adminHealthManager));
    }

    /// <summary>
    /// Return the five admin-dashboard health pills.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<AdminHealthOverviewDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<AdminHealthOverviewDto>>> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var overview = await _adminHealthManager.GetOverviewAsync(cancellationToken).ConfigureAwait(false);
        return Ok(ApiResponse<AdminHealthOverviewDto>.Ok(overview));
    }
}
