using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;
using System.Collections.Concurrent;

namespace SailNexus.Hubs;

/// <summary>
/// Scheduling telemetry. Clients only manage their own group membership
/// (job groups, their own <c>User_{id}_Schedule</c> group, and — for admins —
/// the <c>AdminScheduling</c>/<c>ConflictNotifications</c> groups).
///
/// FIND-002 / S16: no client-invokable send/broadcast methods; job and
/// conflict updates are pushed server-side via the
/// <see cref="SchedulingHubExtensions"/> helpers on <c>IHubContext&lt;SchedulingHub&gt;</c>.
/// </summary>
[Authorize]
public class SchedulingHub : Hub
{
    private readonly ILogger<SchedulingHub> _logger;
    private static readonly ConcurrentDictionary<string, List<string>> _adminConnections = new();
    private static readonly ConcurrentDictionary<string, DateTime> _lastActivity = new();
    private const int MAX_ADMIN_CONNECTIONS = 20;

    public SchedulingHub(ILogger<SchedulingHub> logger)
    {
        _logger = logger;
    }

    /// <summary>Lightweight keepalive invoked by frontend to detect zombie connections.</summary>
    public Task Ping() => Task.CompletedTask;

    public async Task JoinJobGroup(int jobId)
    {
        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"Job_{jobId}");
            _logger.LogDebug("Connection {ConnectionId} joined job group {JobId}", Context.ConnectionId, jobId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinJobGroup cancelled for job {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to job group {JobId}", jobId);
        }
    }

    public async Task LeaveJobGroup(int jobId)
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"Job_{jobId}");
            _logger.LogDebug("Connection {ConnectionId} left job group {JobId}", Context.ConnectionId, jobId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveJobGroup cancelled for job {JobId}", jobId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from job group {JobId}", jobId);
        }
    }

    public async Task JoinUserScheduleGroup(string userId)
    {
        if (string.IsNullOrEmpty(userId) || !string.Equals(Context.UserIdentifier, userId, StringComparison.Ordinal))
        {
            _logger.LogWarning("User {CallerId} attempted to access schedule group for user {TargetId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"User_{userId}_Schedule");
            _logger.LogDebug("Connection {ConnectionId} joined user schedule group {UserId}", Context.ConnectionId, userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("JoinUserScheduleGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error adding connection to user schedule group {UserId}", userId);
        }
    }

    public async Task LeaveUserScheduleGroup(string userId)
    {
        if (string.IsNullOrEmpty(userId) || !string.Equals(Context.UserIdentifier, userId, StringComparison.Ordinal))
        {
            _logger.LogWarning("User {CallerId} attempted to access schedule group for user {TargetId}", Context.UserIdentifier, userId);
            return;
        }

        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"User_{userId}_Schedule");
            _logger.LogDebug("Connection {ConnectionId} left user schedule group {UserId}", Context.ConnectionId, userId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveUserScheduleGroup cancelled for user {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from user schedule group {UserId}", userId);
        }
    }

    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task JoinAdminSchedulingGroup()
    {
        var userId = Context.UserIdentifier;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId) && isAdmin)
        {
            try
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "AdminScheduling");
                _logger.LogInformation("Admin user {UserId} joined admin scheduling group", userId);
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("JoinAdminSchedulingGroup cancelled for user {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding admin user {UserId} to admin scheduling group", userId);
            }
        }
    }

    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task LeaveAdminSchedulingGroup()
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, "AdminScheduling");
            _logger.LogDebug("Connection {ConnectionId} left admin scheduling group", Context.ConnectionId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("LeaveAdminSchedulingGroup cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing connection from admin scheduling group");
        }
    }

    public async Task SubscribeToConflicts()
    {
        var userId = Context.UserIdentifier;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId) && isAdmin)
        {
            try
            {
                await Groups.AddToGroupAsync(Context.ConnectionId, "ConflictNotifications");
                _logger.LogInformation("Admin user {UserId} subscribed to conflict notifications", userId);
            }
            catch (OperationCanceledException)
            {
                _logger.LogDebug("SubscribeToConflicts cancelled for user {UserId}", userId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error subscribing user {UserId} to conflict notifications", userId);
            }
        }
    }

    public async Task UnsubscribeFromConflicts()
    {
        try
        {
            await Groups.RemoveFromGroupAsync(Context.ConnectionId, "ConflictNotifications");
            _logger.LogDebug("Connection {ConnectionId} unsubscribed from conflict notifications", Context.ConnectionId);
        }
        catch (OperationCanceledException)
        {
            _logger.LogDebug("UnsubscribeFromConflicts cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unsubscribing connection from conflict notifications");
        }
    }

    public override async Task OnConnectedAsync()
    {
        var userId = Context.UserIdentifier;
        var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;

        if (!string.IsNullOrEmpty(userId))
        {
            if (isAdmin)
            {
                if (!await EnforceAdminConnectionLimitsAsync(userId))
                {
                    _logger.LogWarning("Admin connection limit exceeded for user {UserId}", userId);
                    Context.Abort();
                    return;
                }

                TrackAdminConnection(userId, Context.ConnectionId);
                await Groups.AddToGroupAsync(Context.ConnectionId, "AdminScheduling");
                await Groups.AddToGroupAsync(Context.ConnectionId, "ConflictNotifications");
                _logger.LogInformation("Admin user {UserId} connected to scheduling hub and joined admin groups", userId);
            }
            else
            {
                _logger.LogInformation("User {UserId} connected to scheduling hub", userId);
            }

            _lastActivity[Context.ConnectionId] = DateTime.UtcNow;
        }
        else
        {
            _logger.LogWarning("Anonymous user connected to scheduling hub - connection will be limited");
        }

        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        var userId = Context.UserIdentifier;
        if (!string.IsNullOrEmpty(userId))
        {
            var isAdmin = Context.User?.IsInRole("Admin") == true || Context.User?.IsInRole("SuperAdmin") == true;
            if (isAdmin)
            {
                CleanupAdminConnection(userId, Context.ConnectionId);
            }

            _lastActivity.TryRemove(Context.ConnectionId, out _);

            if (exception != null)
            {
                _logger.LogWarning(exception, "User {UserId} disconnected from scheduling hub with error", userId);
            }
            else
            {
                _logger.LogInformation("User {UserId} disconnected from scheduling hub", userId);
            }
        }

        await base.OnDisconnectedAsync(exception);
    }

    private Task<bool> EnforceAdminConnectionLimitsAsync(string userId)
    {
        var connections = _adminConnections.GetOrAdd(userId, _ => new List<string>());

        // Mutate in-place under the same lock that TrackAdminConnection uses,
        // preventing a TOCTOU race where a concurrent connection slips in
        // between the count check and an assignment-based replacement.
        int activeCount;
        lock (connections)
        {
            connections.RemoveAll(connectionId =>
                !_lastActivity.ContainsKey(connectionId) ||
                DateTime.UtcNow - _lastActivity[connectionId] >= TimeSpan.FromMinutes(30));
            activeCount = connections.Count;
        }

        return Task.FromResult(activeCount < MAX_ADMIN_CONNECTIONS);
    }

    private void TrackAdminConnection(string userId, string connectionId)
    {
        var connections = _adminConnections.GetOrAdd(userId, _ => new List<string>());
        lock (connections)
        {
            if (!connections.Contains(connectionId))
            {
                connections.Add(connectionId);
            }
        }
    }

    private void CleanupAdminConnection(string userId, string connectionId)
    {
        if (_adminConnections.TryGetValue(userId, out var connections))
        {
            lock (connections)
            {
                connections.Remove(connectionId);
                if (connections.Count == 0)
                {
                    _adminConnections.TryRemove(userId, out _);
                }
            }
        }
    }

    public Task<object> GetHubHealth()
    {
        try
        {
            object result = new
            {
                Status = "Healthy",
                ActiveAdminConnections = _adminConnections.Values.Sum(list => list.Count),
                TotalConnections = _lastActivity.Count,
                AdminUsers = _adminConnections.Count,
                Timestamp = DateTime.UtcNow
            };
            return Task.FromResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduling hub health");
            object result = new
            {
                Status = "Unhealthy",
                Error = ex.Message,
                Timestamp = DateTime.UtcNow
            };
            return Task.FromResult(result);
        }
    }
}

public static class SchedulingHubExtensions
{
    public static async Task NotifyJobStatusChanged(this IHubContext<SchedulingHub> hubContext, int jobId, JobStatus oldStatus, JobStatus newStatus, string? message = null)
    {
        // Numeric enum values match the frontend TypeScript enum.
        var statusUpdate = new
        {
            jobId = jobId,
            oldStatus = (int)oldStatus,
            newStatus = (int)newStatus,
            message = message,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"Job_{jobId}").SendAsync(SignalRMethods.Scheduling.JobStatusChanged, statusUpdate);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobStatusChanged, statusUpdate);
    }

    public static async Task NotifyJobExecutionStarted(this IHubContext<SchedulingHub> hubContext, int jobId, int executionId)
    {
        var executionData = new
        {
            jobId = jobId,
            executionId = executionId,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"Job_{jobId}").SendAsync(SignalRMethods.Scheduling.JobExecutionStarted, executionData);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobExecutionStarted, executionData);
    }

    public static async Task NotifyJobExecutionCompleted(this IHubContext<SchedulingHub> hubContext, int jobId, int executionId, bool success, string? result = null)
    {
        var completionData = new
        {
            jobId = jobId,
            executionId = executionId,
            success = success,
            result = result,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"Job_{jobId}").SendAsync(SignalRMethods.Scheduling.JobExecutionCompleted, completionData);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobExecutionCompleted, completionData);
    }

    public static async Task NotifyConflictDetected(this IHubContext<SchedulingHub> hubContext, ScheduleConflictDto conflict)
    {
        var conflictNotification = new
        {
            conflictId = conflict.Id,
            severity = conflict.Severity.ToString(),
            message = conflict.Description,
            affectedJobs = conflict.ConflictingJobs?.Select(j => j.Id).ToList() ?? new List<int>(),
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group("ConflictNotifications").SendAsync(SignalRMethods.Scheduling.ConflictDetected, conflictNotification);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.ConflictDetected, conflictNotification);
    }

    public static async Task NotifyConflictResolved(this IHubContext<SchedulingHub> hubContext, int conflictId, string resolutionMethod)
    {
        var resolutionData = new
        {
            conflictId = conflictId,
            resolutionMethod = resolutionMethod,
            resolutionMessage = $"Conflict {conflictId} resolved using {resolutionMethod}",
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group("ConflictNotifications").SendAsync(SignalRMethods.Scheduling.ConflictResolved, resolutionData);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.ConflictResolved, resolutionData);
    }

    public static async Task NotifyScheduleOptimized(this IHubContext<SchedulingHub> hubContext, int optimizedJobs, double improvementScore)
    {
        var optimizationData = new
        {
            optimizedJobs = optimizedJobs,
            improvementScore = improvementScore,
            improvements = new
            {
                conflictsReduced = optimizedJobs > 0 ? Math.Max(1, optimizedJobs / 3) : 0,
                efficiencyGain = Math.Round(improvementScore * 100, 2)
            },
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.ScheduleOptimized, optimizationData);
    }

    public static async Task NotifyUserScheduleUpdate(this IHubContext<SchedulingHub> hubContext, string userId, string updateType, object data)
    {
        var updateData = new
        {
            type = updateType,
            data = data,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"User_{userId}_Schedule").SendAsync(SignalRMethods.Scheduling.ScheduleUpdate, updateData);
    }

    public static async Task NotifySystemAlert(this IHubContext<SchedulingHub> hubContext, JobAlertDto alert)
    {
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scraper.SystemAlert, alert);
    }

    public static async Task NotifyJobCreated(this IHubContext<SchedulingHub> hubContext, object job)
    {
        var jobData = new
        {
            type = "job_created",
            jobId = job.GetType().GetProperty("Id")?.GetValue(job),
            data = job,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobCreated, jobData);
    }

    public static async Task NotifyJobUpdated(this IHubContext<SchedulingHub> hubContext, object job)
    {
        var jobId = job.GetType().GetProperty("Id")?.GetValue(job);
        var jobData = new
        {
            type = "job_updated",
            jobId = jobId,
            data = job,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"Job_{jobId}").SendAsync(SignalRMethods.Scheduling.JobUpdated, jobData);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobUpdated, jobData);
    }

    public static async Task NotifyJobDeleted(this IHubContext<SchedulingHub> hubContext, int jobId)
    {
        var deletionData = new
        {
            type = "job_deleted",
            jobId = jobId,
            timestamp = DateTime.UtcNow
        };

        await hubContext.Clients.Group($"Job_{jobId}").SendAsync(SignalRMethods.Scheduling.JobDeleted, deletionData);
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.JobDeleted, deletionData);
    }

    public static async Task NotifyAnalyticsUpdated(this IHubContext<SchedulingHub> hubContext, object analytics)
    {
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.AnalyticsUpdated, analytics);
    }

    public static async Task NotifyDashboardUpdated(this IHubContext<SchedulingHub> hubContext, object dashboard)
    {
        await hubContext.Clients.Group("AdminScheduling").SendAsync(SignalRMethods.Scheduling.DashboardUpdated, dashboard);
    }
}
