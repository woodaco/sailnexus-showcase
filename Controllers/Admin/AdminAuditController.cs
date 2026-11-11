using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Admin;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin audit log controller for tracking administrative actions
/// </summary>
[ApiController]
[Route("api/admin/audit")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class AdminAuditController : ControllerBase
{
    private readonly IAdminAuditManager _adminAuditManager;
    private readonly ILogger<AdminAuditController> _logger;

    public AdminAuditController(IAdminAuditManager adminAuditManager, ILogger<AdminAuditController> logger)
    {
        _adminAuditManager = adminAuditManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<PagedResult<AdminAuditLogDto>>>> GetAuditLogs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? action = null,
        [FromQuery] string? userId = null,
        [FromQuery] string? entityType = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] string? search = null)
    {
        try
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 100);
            var result = await _adminAuditManager.GetAuditLogsAsync(page, pageSize, action, userId, entityType, startDate, endDate, search);
            return Ok(ApiResponse<PagedResult<AdminAuditLogDto>>.Ok(result,
                $"Retrieved {result.Items.Count} audit logs"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving audit logs");
            return StatusCode(500, ApiResponse<PagedResult<AdminAuditLogDto>>.Fail("Error retrieving audit logs", "RETRIEVE_ERROR"));
        }
    }

    [HttpGet("statistics")]
    public async Task<ActionResult<ApiResponse<AuditStatisticsDto>>> GetAuditStatistics(
        [FromQuery] int days = 30)
    {
        try
        {
            var stats = await _adminAuditManager.GetAuditStatisticsAsync(days);
            return Ok(ApiResponse<AuditStatisticsDto>.Ok(stats, "Audit statistics retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving audit statistics");
            return StatusCode(500, ApiResponse<AuditStatisticsDto>.Fail("An internal error occurred while retrieving statistics.", "STATISTICS_ERROR"));
        }
    }

    [HttpGet("export/csv")]
    public async Task<ActionResult> ExportAuditLogsCsv(
        [FromQuery] string? action = null,
        [FromQuery] string? userId = null,
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null)
    {
        try
        {
            var (fileContents, contentType, fileName) = await _adminAuditManager.ExportAuditLogsCsvAsync(action, userId, startDate, endDate);
            return File(fileContents, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting audit logs to CSV");
            return BadRequest("Error exporting audit logs");
        }
    }

    /// <summary>
    /// Clear old audit logs (SuperAdmin only)
    /// </summary>
    [HttpDelete("cleanup")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> CleanupOldAuditLogs([FromQuery] int daysToKeep = 90)
    {
        try
        {
            var deletedCount = await _adminAuditManager.CleanupOldAuditLogsAsync(daysToKeep);
            return Ok(ApiResponse<object>.Ok(new { deleted = deletedCount }, $"Cleaned up {deletedCount} old audit logs"));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up audit logs");
            return StatusCode(500, ApiResponse<object>.Fail("Error cleaning up audit logs", "CLEANUP_ERROR"));
        }
    }
}
