using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure;
using SailNexus.Services.Analytics;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Controllers.Admin;

/// <summary>
/// Admin-only operations on stack containers (start / stop / restart /
/// stream logs). Acts as the action surface behind the SystemMetrics
/// dashboard panel — the snapshot endpoint that powers the panel itself
/// lives on <see cref="AdminAnalyticsController"/>.
///
/// Security: every endpoint resolves the container by name and refuses
/// the action unless the resolved container passes
/// <see cref="DockerContainerInventory.IsInScope"/> (compose project
/// starting with <c>sailnexus</c>, or label
/// <c>com.sailnexus.managed=true</c>, or name prefix
/// <c>sailnexus-llama-</c>). The backend mounts the host docker.sock so
/// without this allowlist a request like
/// <c>/api/admin/system/containers/postgres/stop</c> could take down
/// arbitrary host containers.
///
/// The backend's own container is additionally blocked from Stop /
/// Restart so the admin can't accidentally evict the page they're
/// looking at.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/system/containers")]
public class SystemContainersController : ControllerBase
{
    private const int StopTimeoutSeconds = 15;

    private readonly IDockerContainerInventory _inventory;
    private readonly IDockerContainerLifecycle _lifecycle;
    private readonly IDockerLogsAndJobs _logs;
    private readonly ICacheService _cache;
    private readonly ILogger<SystemContainersController> _logger;
    private readonly ManagedLlmOptions _options;

    public SystemContainersController(
        IDockerContainerInventory inventory,
        IDockerContainerLifecycle lifecycle,
        IDockerLogsAndJobs logs,
        ICacheService cache,
        ILogger<SystemContainersController> logger,
        IOptions<ManagedLlmOptions> options)
    {
        _inventory = inventory;
        _lifecycle = lifecycle;
        _logs = logs;
        _cache = cache;
        _logger = logger;
        _options = options.Value;
    }

    /// <summary>
    /// List every container in the SailNexus stack (dev, e2e, test, plus
    /// dynamically-spawned managed llama-server siblings labelled
    /// <c>com.sailnexus.managed=true</c>). Powers the
    /// <c>/admin/infra/containers</c> page.
    /// </summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<List<SystemContainerSummary>>), 200)]
    public async Task<ActionResult<ApiResponse<List<SystemContainerSummary>>>> List(CancellationToken ct)
    {
        var containers = await _inventory.ListSailNexusAsync(ct);
        var selfHostname = Environment.MachineName;
        var summaries = containers
            .Select(c =>
            {
                var name = (c.Names?.FirstOrDefault() ?? c.ID).TrimStart('/');
                var project = c.Labels != null && c.Labels.TryGetValue("com.docker.compose.project", out var p)
                    ? p
                    : (c.Labels != null && c.Labels.TryGetValue("com.sailnexus.managed", out var _)
                        ? "managed-llm"
                        : null);
                var service = c.Labels != null && c.Labels.TryGetValue("com.docker.compose.service", out var s)
                    ? s
                    : null;
                var isSelf = !string.IsNullOrEmpty(selfHostname)
                             && c.ID.StartsWith(selfHostname, StringComparison.OrdinalIgnoreCase);
                return new SystemContainerSummary
                {
                    Name = name,
                    Id = c.ID,
                    Image = c.Image,
                    State = c.State ?? "unknown",
                    Status = c.Status ?? "",
                    Project = project,
                    Service = service,
                    CreatedUnix = new DateTimeOffset(c.Created, TimeSpan.Zero).ToUnixTimeSeconds(),
                    IsSelf = isSelf,
                    IsManaged = c.Labels != null && c.Labels.ContainsKey("com.sailnexus.managed"),
                };
            })
            .OrderBy(c => c.Project ?? "_")
            .ThenBy(c => c.Service ?? c.Name)
            .ToList();

        return Ok(ApiResponse<List<SystemContainerSummary>>.Ok(summaries));
    }

    [HttpPost("{name}/start")]
    [ProducesResponseType(typeof(ApiResponse<object>), 200)]
    [ProducesResponseType(typeof(ApiResponse<object>), 403)]
    [ProducesResponseType(typeof(ApiResponse<object>), 404)]
    public Task<IActionResult> Start(string name, CancellationToken ct) =>
        ExecuteAsync(name, allowSelf: true, async (id, _) =>
        {
            await _lifecycle.StartAsync(id, ct);
            _logger.LogInformation("Admin started container {Name}", name);
        }, ct);

    [HttpPost("{name}/stop")]
    [ProducesResponseType(typeof(ApiResponse<object>), 200)]
    [ProducesResponseType(typeof(ApiResponse<object>), 403)]
    [ProducesResponseType(typeof(ApiResponse<object>), 404)]
    public Task<IActionResult> Stop(string name, CancellationToken ct) =>
        ExecuteAsync(name, allowSelf: false, async (id, _) =>
        {
            await _lifecycle.StopAsync(id, StopTimeoutSeconds, ct);
            _logger.LogInformation("Admin stopped container {Name}", name);
        }, ct);

    [HttpPost("{name}/restart")]
    [ProducesResponseType(typeof(ApiResponse<object>), 200)]
    [ProducesResponseType(typeof(ApiResponse<object>), 403)]
    [ProducesResponseType(typeof(ApiResponse<object>), 404)]
    public Task<IActionResult> Restart(string name, CancellationToken ct) =>
        ExecuteAsync(name, allowSelf: false, async (id, _) =>
        {
            await _lifecycle.RestartAsync(id, StopTimeoutSeconds, ct);
            _logger.LogInformation("Admin restarted container {Name}", name);
        }, ct);

    /// <summary>
    /// Server-Sent Events stream of container logs. Mirrors
    /// <c>ManagedLlmInstanceController.Logs</c> but keyed by name with
    /// the same allowlist gate as the action endpoints — same code path
    /// as the managed-LLM logs viewer so the frontend reuses one
    /// component.
    /// </summary>
    [HttpGet("{name}/logs")]
    public async Task Logs(string name, CancellationToken ct)
    {
        var resolved = await ResolveAsync(name, ct);
        if (resolved is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("X-Accel-Buffering", "no");

        try
        {
            await foreach (var entry in _logs.StreamLogsAsync(resolved.Id, ct))
            {
                var payload = System.Text.Json.JsonSerializer.Serialize(
                    new { line = entry.Line, stream = entry.Stream });
                await Response.WriteAsync($"data: {payload}\n\n", ct);
                await Response.Body.FlushAsync(ct);
            }
        }
        catch (OperationCanceledException) { /* client disconnect */ }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "Log stream for {Name} ended with error", name);
        }
    }

    // ---- helpers ----

    private async Task<IActionResult> ExecuteAsync(
        string name,
        bool allowSelf,
        Func<string, ResolvedContainer, Task> action,
        CancellationToken ct)
    {
        if (!_options.AllowContainerActions)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable,
                ApiResponse.ServiceUnavailable(
                    "Container actions are disabled by configuration (ManagedLlm:AllowContainerActions)."));
        }

        var resolved = await ResolveAsync(name, ct);
        if (resolved is null)
        {
            return NotFound(ApiResponse.NotFound($"No SailNexus container named '{name}'"));
        }
        if (!allowSelf && resolved.IsSelf)
        {
            return StatusCode(StatusCodes.Status403Forbidden,
                ApiResponse.Fail(
                    "Refusing to act on the backend's own container — that would kill this admin session.",
                    "SELF_PROTECTION"));
        }

        try
        {
            await action(resolved.Id, resolved);
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "Container action failed for {Name}", name);
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse.Fail(exc.Message, "DOCKER_ACTION_FAILED"));
        }

        // The system-metrics endpoint caches snapshots for 30s; without
        // this invalidation the admin would press Stop and watch the
        // card sit at "running" until the cache expired.
        await _cache.RemoveAsync(AnalyticsCacheKeys.SystemMetrics(), ct);

        return Ok(ApiResponse.Ok("OK"));
    }

    private async Task<ResolvedContainer?> ResolveAsync(string name, CancellationToken ct)
    {
        // Reject path-traversal-ish names up front. Docker container
        // names match [a-zA-Z0-9][a-zA-Z0-9_.-]+ so anything outside
        // that can't be a real container and is almost certainly an
        // attempt to confuse the lookup.
        if (string.IsNullOrWhiteSpace(name) || name.Length > 256
            || name.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_' or '.')))
        {
            return null;
        }

        var containers = await _inventory.ListSailNexusAsync(ct);
        var match = containers.FirstOrDefault(c =>
            c.Names is not null
            && c.Names.Any(n => string.Equals(n.TrimStart('/'), name, StringComparison.Ordinal)));
        if (match is null) return null;

        var selfHostname = Environment.MachineName;
        var isSelf = !string.IsNullOrEmpty(selfHostname)
                     && match.ID.StartsWith(selfHostname, StringComparison.OrdinalIgnoreCase);
        return new ResolvedContainer(match.ID, isSelf);
    }

    private sealed record ResolvedContainer(string Id, bool IsSelf);
}

/// <summary>
/// Public wire model for <see cref="SystemContainersController.List"/> rows.
/// </summary>
public sealed class SystemContainerSummary
{
    public required string Name { get; init; }
    public required string Id { get; init; }
    public string? Image { get; init; }
    public required string State { get; init; }
    public required string Status { get; init; }
    public string? Project { get; init; }
    public string? Service { get; init; }
    public long CreatedUnix { get; init; }
    public bool IsSelf { get; init; }
    public bool IsManaged { get; init; }
}
