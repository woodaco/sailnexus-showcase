using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Services.Semantic.Sub;

namespace SailNexus.Controllers.Clusters;

/// <summary>
/// Operator endpoints for clustering maintenance: reconcile (re-enqueue
/// stale boats so their Qdrant points refresh) and reindex (re-embed
/// every active boat, or only the stale ones, depending on scope). Every
/// call writes a <see cref="ClusterMaintenanceRun"/> audit row visible at
/// <c>GET /api/admin/clusters/maintenance/runs</c>.
/// </summary>
[ApiController]
[Route("api/admin/clusters")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public sealed class ClusterMaintenanceController : ControllerBase
{
    private readonly IClusterMaintenanceService _maintenance;

    public ClusterMaintenanceController(IClusterMaintenanceService maintenance)
    {
        _maintenance = maintenance;
    }

    private string CurrentUserId =>
        User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "anonymous";

    public sealed record MaintenanceRunDto(
        int Id,
        string Kind,
        string? Scope,
        DateTime StartedAt,
        DateTime? FinishedAt,
        string Status,
        int ItemsConsidered,
        int ItemsAffected,
        int ItemsSkipped,
        int ItemsFailed,
        string? Notes,
        string? ErrorMessage,
        string TriggeredByUserId);

    public sealed record ReconcileRequest(string? Notes);
    public sealed record ReindexRequest(string Scope, string? Notes);

    [HttpPost("reconcile")]
    [ProducesResponseType(typeof(ApiResponse<MaintenanceRunDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<MaintenanceRunDto>>> Reconcile(
        [FromBody] ReconcileRequest? request,
        CancellationToken ct)
    {
        var run = await _maintenance.ReconcileAsync(CurrentUserId, request?.Notes, ct);
        return Ok(ApiResponse<MaintenanceRunDto>.Ok(MapRun(run)));
    }

    [HttpPost("reindex")]
    [ProducesResponseType(typeof(ApiResponse<MaintenanceRunDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<MaintenanceRunDto>>> Reindex(
        [FromBody] ReindexRequest request,
        CancellationToken ct)
    {
        var scope = string.IsNullOrWhiteSpace(request?.Scope) ? "stale" : request!.Scope;
        var run = await _maintenance.ReindexAsync(scope, CurrentUserId, request?.Notes, ct);
        return Ok(ApiResponse<MaintenanceRunDto>.Ok(MapRun(run)));
    }

    [HttpGet("maintenance/runs")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<MaintenanceRunDto>>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<MaintenanceRunDto>>>> ListRuns(
        [FromQuery] int limit = 25,
        CancellationToken ct = default)
    {
        var runs = await _maintenance.ListRunsAsync(limit, ct);
        return Ok(ApiResponse<IReadOnlyList<MaintenanceRunDto>>.Ok(runs.Select(MapRun).ToList()));
    }

    private static MaintenanceRunDto MapRun(ClusterMaintenanceRun r) => new(
        r.Id,
        r.Kind.ToString(),
        r.Scope,
        r.StartedAt,
        r.FinishedAt,
        r.Status.ToString(),
        r.ItemsConsidered,
        r.ItemsAffected,
        r.ItemsSkipped,
        r.ItemsFailed,
        r.Notes,
        r.ErrorMessage,
        r.TriggeredByUserId);
}
