using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Infrastructure;
using System.Security.Claims;

namespace SailNexus.Hubs;

/// <summary>
/// Real-time scraper monitoring hub. SPA + Python service connect to
/// subscribe to group broadcasts; all outbound traffic originates from
/// stream consumers / background services via <see cref="IHubContext{T}"/>.
///
/// W1-11: This hub deliberately exposes NO client-invokable
/// <c>Send*</c> / <c>Log*</c> server methods. Per CLAUDE.md
/// ("broadcasts originate inside the stream consumer — never from
/// inbound HTTP handlers"), the same rule applies to inbound hub
/// methods: any authenticated client could otherwise call them and
/// forge admin-visible events. Client surface is now strictly
/// subscription RPCs (Join/Leave group) plus a Ping keepalive.
/// </summary>
[Authorize]
public class ScraperHub : Hub
{
    private readonly ILogger<ScraperHub> _logger;
    private readonly IApiKeyService _apiKeyService;

    public ScraperHub(
        ILogger<ScraperHub> logger,
        IApiKeyService apiKeyService)
    {
        _logger = logger;
        _apiKeyService = apiKeyService;
    }

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    public async Task JoinMonitoringGroup()
    {
        var userId = Context.UserIdentifier;
        await Groups.AddToGroupAsync(Context.ConnectionId, "MonitoringGroup");
        _logger.LogInformation("User {UserId} (connection {ConnectionId}) joined monitoring group", userId ?? "anonymous", Context.ConnectionId);
    }

    public async Task LeaveMonitoringGroup()
    {
        var userId = Context.UserIdentifier;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "MonitoringGroup");
        _logger.LogInformation("User {UserId} (connection {ConnectionId}) left monitoring group", userId ?? "anonymous", Context.ConnectionId);
    }

    /// <summary>Join a run-specific group to receive targeted updates.</summary>
    public async Task JoinRunGroup(int runId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"ScraperRun_{runId}");
        _logger.LogDebug("Client {ConnectionId} joined ScraperRun_{RunId} group", Context.ConnectionId, runId);
    }

    /// <summary>Leave a run-specific group.</summary>
    public async Task LeaveRunGroup(int runId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"ScraperRun_{runId}");
        _logger.LogDebug("Client {ConnectionId} left ScraperRun_{RunId} group", Context.ConnectionId, runId);
    }

    /// <summary>
    /// Admin-only service-monitoring group join. Auth-validated and role-gated.
    /// </summary>
    public async Task JoinServiceMonitoring()
    {
        if (!await ValidateAuthenticationAsync())
            return;

        var userId = Context.UserIdentifier;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId) && isAdmin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, "ServiceMonitoring");
            _logger.LogInformation("Admin user {UserId} joined service monitoring group", userId);
        }
        else
        {
            _logger.LogWarning("Non-admin user {UserId} attempted to join service monitoring group", userId);
        }
    }

    public async Task LeaveServiceMonitoring()
    {
        var userId = Context.UserIdentifier;
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, "ServiceMonitoring");
        _logger.LogInformation("User {UserId} (connection {ConnectionId}) left service monitoring group", userId ?? "anonymous", Context.ConnectionId);
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation(
            "SignalR hub connect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(ScraperHub), Context.ConnectionId, userId ?? "(anonymous)");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier ?? Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        _logger.LogInformation(
            "SignalR hub disconnect: hub={HubName} connectionId={ConnectionId} userId={UserId}",
            nameof(ScraperHub), Context.ConnectionId, userId ?? "(anonymous)");
        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>
    /// X-API-Key (Python service) or Bearer JWT (users). Rejects everything else.
    /// </summary>
    private async Task<bool> ValidateAuthenticationAsync()
    {
        var apiKey = Context.GetHttpContext()?.Request.Headers["X-API-Key"].FirstOrDefault();
        var authHeader = Context.GetHttpContext()?.Request.Headers["Authorization"].FirstOrDefault();

        if (!string.IsNullOrEmpty(apiKey))
        {
            return await ValidateApiKeyAsync(apiKey);
        }

        if (!string.IsNullOrEmpty(authHeader) && authHeader.StartsWith("Bearer "))
        {
            return Context.User?.Identity?.IsAuthenticated == true;
        }

        _logger.LogWarning("Unauthenticated connection attempt from {ConnectionId}", Context.ConnectionId);
        return false;
    }

    private async Task<bool> ValidateApiKeyAsync(string apiKey)
    {
        var isValid = await _apiKeyService.ValidateApiKeyAsync(apiKey);
        if (!isValid)
        {
            _logger.LogWarning("Invalid API key used for ScraperHub connection from {ConnectionId}", Context.ConnectionId);
        }
        return isValid;
    }
}
