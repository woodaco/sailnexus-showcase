using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Admin.SystemStatus;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Services.Admin;
using SailNexus.Services.Analytics;

namespace SailNexus.Controllers.Admin;

// W10-5: HUD / sidebar system status is observability — per admin role
// matrix in PolicyNames.cs, observability surfaces include Moderator.
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
[ApiController]
[Route("api/admin/system-status")]
public sealed class AdminSystemStatusController : ApiControllerBase
{
    private readonly ISidebarSystemStatusService _service;
    private readonly ICacheService _cache;
    private readonly ILogger<AdminSystemStatusController> _logger;

    public AdminSystemStatusController(
        ISidebarSystemStatusService service,
        ICacheService cache,
        ILogger<AdminSystemStatusController> logger)
    {
        _service = service;
        _cache = cache;
        _logger = logger;
    }

    /// <summary>
    /// Aggregate snapshot for the admin sidebar System Status widget.
    /// Cached for <see cref="AnalyticsCachePolicy.SidebarSystemStatus"/>
    /// (10s) so high-traffic admin pages don't hammer the underlying
    /// sources every navigation.
    /// </summary>
    [HttpGet("sidebar")]
    [ProducesResponseType(typeof(ApiResponse<SidebarSystemStatusDto>), 200)]
    public async Task<ActionResult<ApiResponse<SidebarSystemStatusDto>>> GetSidebar(
        CancellationToken ct)
    {
        try
        {
            var snapshot = await _cache.GetOrSetAsync(
                AnalyticsCacheKeys.SidebarSystemStatus(),
                () => _service.GetAsync(ct),
                AnalyticsCachePolicy.SidebarSystemStatus,
                ct);
            return Ok(new ApiResponse<SidebarSystemStatusDto>
            {
                Success = true,
                Data = snapshot,
                Message = "System status retrieved successfully",
            });
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Failed to assemble sidebar system status");
            return StatusCode(500, new ApiResponse<SidebarSystemStatusDto>
            {
                Success = false,
                Message = "Failed to retrieve system status",
                Error = new ApiError { Code = "SIDEBAR_STATUS_ERROR", Message = "An internal error occurred." },
            });
        }
    }
}
