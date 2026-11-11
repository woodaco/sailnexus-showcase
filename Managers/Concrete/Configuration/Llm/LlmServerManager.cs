// ILlmServerManager implementation extracted from the
// ConfigurationManager god-class as part of T-0688 (Wave F sub-slice 1).
// Body identical to the original ConfigurationManager.LlmServers.cs partial.

using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Managers.Abstract.Configuration.Llm;
using SailNexus.Models.Configuration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Managers.Concrete.Configuration.Llm;

public sealed class LlmServerManager : ILlmServerManager
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<LlmServerManager> _logger;
    // Optional: managed-LLM lifecycle. Nullable because the manager is
    // used in paths (tests, seeders) that don't need container lifecycle.
    // When present, toggling `IsEnabled` on a server backed by a managed
    // instance triggers the matching stop/start on the container.
    private readonly IManagedLlmLifecycle? _managedOrchestrator;

    public LlmServerManager(
        SailboatNexusContext context,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<LlmServerManager> logger,
        IManagedLlmLifecycle? managedOrchestrator = null)
    {
        _context = context;
        _pythonReload = pythonReload;
        _logger = logger;
        _managedOrchestrator = managedOrchestrator;
    }

    public async Task<List<LlmServer>> GetAllLlmServersAsync(CancellationToken cancellationToken = default)
    {
        return await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .OrderBy(s => s.Priority)
            .ThenBy(s => s.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<LlmServer?> GetLlmServerAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);
    }

    public async Task<LlmServer> CreateLlmServerAsync(CreateLlmServerRequest request, CancellationToken cancellationToken = default)
    {
        var server = new LlmServer
        {
            Name = request.Name.Trim(),
            Url = request.Url.TrimEnd('/'),
            Priority = request.Priority ?? 10,
            Weight = request.Weight ?? 100,
            MaxConcurrentRequests = request.MaxConcurrentRequests ?? 5,
            IsEnabled = request.IsEnabled ?? true,
            Tags = request.Tags ?? string.Empty,
            Notes = request.Notes ?? string.Empty,
            ServerType = Enum.TryParse<LlmServerType>(request.ServerType, true, out var st)
                ? st : LlmServerType.OpenAICompatible,
            TimeoutSecondsOverride = request.TimeoutSecondsOverride,
            HealthStatus = LlmServerHealthStatus.Unknown,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.LlmServers.Add(server);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Created LLM server: {Name} ({Url})", server.Name, server.Url);

        return server;
    }

    public async Task<LlmServer> UpdateLlmServerAsync(int id, UpdateLlmServerRequest request, CancellationToken cancellationToken = default)
    {
        // Load with ManagedInstance so we can detect whether this server is
        // container-backed and coordinate lifecycle on OperatorEnabled toggles.
        var server = await _context.LlmServers
            .Include(s => s.ManagedInstance)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {id} not found");
        }

        // Store original values for logging + transition detection.
        var originalPriority = server.Priority;
        var wasOperatorEnabled = server.OperatorEnabled;

        // Apply partial updates. IMPORTANT: the wire field `isEnabled` on
        // UpdateLlmServerRequest is the ADMIN TOGGLE — admins don't toggle
        // system state. Route it into OperatorEnabled; IsEnabled stays owned
        // by the orchestrator / reconciler / health monitor.
        if (request.Name != null) server.Name = request.Name.Trim();
        if (request.Url != null) server.Url = request.Url.TrimEnd('/');
        if (request.Priority.HasValue) server.Priority = request.Priority.Value;
        if (request.Weight.HasValue) server.Weight = request.Weight.Value;
        if (request.MaxConcurrentRequests.HasValue) server.MaxConcurrentRequests = request.MaxConcurrentRequests.Value;
        if (request.IsEnabled.HasValue) server.OperatorEnabled = request.IsEnabled.Value;
        if (request.Tags != null) server.Tags = request.Tags;
        if (request.Notes != null) server.Notes = request.Notes;
        if (request.ServerType != null && Enum.TryParse<LlmServerType>(request.ServerType, true, out var serverType))
            server.ServerType = serverType;

        // Server-level overrides (tuning moved to LlmServerModelConfig).
        if (request.TimeoutSecondsOverride.HasValue)
            server.TimeoutSecondsOverride = request.TimeoutSecondsOverride.Value;

        server.UpdatedAt = DateTime.UtcNow;

        // Explicitly mark properties as modified
        var entry = _context.Entry(server);
        entry.Property(s => s.Priority).IsModified = true;
        entry.Property(s => s.Weight).IsModified = true;
        entry.Property(s => s.MaxConcurrentRequests).IsModified = true;
        entry.Property(s => s.OperatorEnabled).IsModified = true;
        entry.Property(s => s.UpdatedAt).IsModified = true;
        if (request.Name != null) entry.Property(s => s.Name).IsModified = true;
        if (request.Url != null) entry.Property(s => s.Url).IsModified = true;
        if (request.Tags != null) entry.Property(s => s.Tags).IsModified = true;
        if (request.Notes != null) entry.Property(s => s.Notes).IsModified = true;
        if (request.ServerType != null) entry.Property(s => s.ServerType).IsModified = true;

        if (entry.State != EntityState.Modified)
        {
            entry.State = EntityState.Modified;
        }

        await _context.SaveChangesAsync(cancellationToken);

        // Stop-on-disable / start-on-enable for container-backed servers.
        // External BYO servers (BFG Ollama, cloud providers) have no
        // ManagedInstance — they just get their routing toggled via
        // OperatorEnabled and the Python bootstrap filter picks it up.
        if (_managedOrchestrator is not null
            && server.ManagedInstance is not null
            && request.IsEnabled.HasValue
            && wasOperatorEnabled != server.OperatorEnabled)
        {
            var instanceId = server.ManagedInstance.Id;
            if (!server.OperatorEnabled)
            {
                _logger.LogInformation(
                    "Operator disabled server {ServerId} ({Name}) — stopping managed instance {InstanceId}",
                    server.Id, server.Name, instanceId);
                _ = Task.Run(async () =>
                {
                    try { await _managedOrchestrator.StopAsync(instanceId, CancellationToken.None); }
                    catch (Exception exc)
                    {
                        _logger.LogWarning(exc,
                            "Background stop of managed instance {InstanceId} failed", instanceId);
                    }
                });
            }
            else
            {
                _logger.LogInformation(
                    "Operator enabled server {ServerId} ({Name}) — starting managed instance {InstanceId}",
                    server.Id, server.Name, instanceId);
                _ = Task.Run(async () =>
                {
                    try { await _managedOrchestrator.StartAsync(instanceId, CancellationToken.None); }
                    catch (Exception exc)
                    {
                        _logger.LogWarning(exc,
                            "Background start of managed instance {InstanceId} failed", instanceId);
                    }
                });
            }
        }

        // Detach and reload for accurate return
        _context.Entry(server).State = EntityState.Detached;
        var reloadedServer = await _context.LlmServers
            .AsNoTracking()
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        _logger.LogInformation("Updated LLM server: {Id} ({Name}). Priority changed from {OldPriority} to {NewPriority}",
            id, reloadedServer?.Name, originalPriority, reloadedServer?.Priority);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return reloadedServer ?? server;
    }

    public async Task DeleteLlmServerAsync(int id, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {id} not found");
        }

        // Remove model configs first if any
        if (server.ModelConfigs != null && server.ModelConfigs.Any())
        {
            _context.LlmServerModelConfigs.RemoveRange(server.ModelConfigs);
        }

        _context.LlmServers.Remove(server);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Deleted LLM server: {Id} ({Name})", id, server.Name);
    }

    public async Task<bool> LlmServerUrlExistsAsync(string url, int? excludeId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.LlmServers.Where(s => s.Url.ToLower() == url.ToLower());
        if (excludeId.HasValue)
        {
            query = query.Where(s => s.Id != excludeId.Value);
        }
        return await query.AnyAsync(cancellationToken);
    }

    public async Task UpdateLlmServerHealthAsync(int id, bool isHealthy, double responseTimeMs, List<string>? loadedModels, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers.FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {id} not found");
        }

        server.LastHealthCheck = DateTime.UtcNow;
        server.LastResponseTimeMs = responseTimeMs;

        if (isHealthy)
        {
            server.HealthStatus = LlmServerHealthStatus.Healthy;
            server.ConsecutiveFailures = 0;
            if (loadedModels != null)
            {
                server.LoadedModels = string.Join(",", loadedModels);
            }
        }
        else
        {
            server.ConsecutiveFailures++;
            server.HealthStatus = server.ConsecutiveFailures >= 3
                ? LlmServerHealthStatus.Offline
                : LlmServerHealthStatus.Unhealthy;
        }

        server.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<LlmServer> UpdateLlmServerMetricsAsync(int id, UpdateLlmServerMetricsRequest request, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {id} not found");
        }

        // HealthStatus is AUTHORITATIVE from C# side — see BatchUpdateServerHealthAsync
        // comment. Python pushes metrics; the status enum is never accepted from
        // an external caller via these endpoints.
        if (request.LastResponseTimeMs.HasValue) server.LastResponseTimeMs = request.LastResponseTimeMs.Value;
        if (request.LastCpuPercent.HasValue) server.LastCpuPercent = request.LastCpuPercent.Value;
        if (request.LastMemoryPercent.HasValue) server.LastMemoryPercent = request.LastMemoryPercent.Value;
        if (request.LastGpuMemoryPercent.HasValue) server.LastGpuMemoryPercent = request.LastGpuMemoryPercent.Value;
        if (request.ConsecutiveFailures.HasValue) server.ConsecutiveFailures = request.ConsecutiveFailures.Value;
        if (request.TotalRequestsProcessed.HasValue) server.TotalRequestsProcessed = request.TotalRequestsProcessed.Value;
        if (request.TotalSuccessfulRequests.HasValue) server.TotalSuccessfulRequests = request.TotalSuccessfulRequests.Value;
        if (request.TotalFailedRequests.HasValue) server.TotalFailedRequests = request.TotalFailedRequests.Value;
        if (request.AverageResponseTimeMs.HasValue) server.AverageResponseTimeMs = request.AverageResponseTimeMs.Value;
        if (request.LoadedModels != null) server.LoadedModels = request.LoadedModels;

        server.LastHealthCheck = DateTime.UtcNow;
        server.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Updated metrics for LLM server {Id} ({Name})", id, server.Name);

        return server;
    }

    public async Task<List<LlmServer>> GetEnabledLlmServersForPythonAsync(CancellationToken cancellationToken = default)
    {
        // Python only ever sees servers that are BOTH admin-enabled AND
        // system-online. This keeps operator-disabled servers out of the
        // router's rotation without any client-side check needed.
        return await _context.LlmServers
            .Include(s => s.ModelConfigs)
            // Pull the inverse 1:1 so the bootstrap DTO can surface
            // ManagedInstance.Id without a second round-trip — Python's
            // router needs it to address the touch endpoint.
            .Include(s => s.ManagedInstance)
            .Where(s => s.OperatorEnabled && s.IsEnabled && s.HealthStatus != LlmServerHealthStatus.Maintenance)
            .OrderBy(s => s.Priority)
            .ThenByDescending(s => s.Weight)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> BatchUpdateServerHealthAsync(List<BatchHealthUpdateItem> healthUpdates, CancellationToken cancellationToken = default)
    {
        if (healthUpdates == null || healthUpdates.Count == 0)
        {
            return 0;
        }

        var serverIds = healthUpdates
            .Where(h => h.ServerId.HasValue)
            .Select(h => h.ServerId!.Value)
            .ToList();

        var servers = await _context.LlmServers
            .Where(s => serverIds.Contains(s.Id))
            .ToDictionaryAsync(s => s.Id, cancellationToken);

        int updatedCount = 0;

        foreach (var update in healthUpdates)
        {
            if (!update.ServerId.HasValue || !servers.TryGetValue(update.ServerId.Value, out var server))
            {
                continue;
            }

            // HealthStatus is AUTHORITATIVE from the C# side (`LlmServerHealthMonitorService`
            // every 30s + `/test` button + orchestrator lifecycle writes). The Python
            // router previously pushed its own in-memory Degraded flag here, which
            // stuck servers in "Degraded" for minutes after any transient timeout —
            // confusing operators with a red badge on servers running at 100% success
            // rate. We deliberately IGNORE `update.HealthStatus` in this path and let
            // Python push only the telemetry fields below.

            // Update metrics (clamp response times to non-negative — clock skew can produce negative deltas)
            if (update.ResponseTimeMs.HasValue) server.LastResponseTimeMs = Math.Max(0, update.ResponseTimeMs.Value);
            if (update.CpuPercent.HasValue) server.LastCpuPercent = update.CpuPercent.Value;
            if (update.MemoryPercent.HasValue) server.LastMemoryPercent = update.MemoryPercent.Value;
            if (update.GpuMemoryPercent.HasValue) server.LastGpuMemoryPercent = update.GpuMemoryPercent.Value;
            if (update.ConsecutiveFailures.HasValue) server.ConsecutiveFailures = update.ConsecutiveFailures.Value;
            if (update.AvgResponseTime.HasValue) server.AverageResponseTimeMs = Math.Max(0, update.AvgResponseTime.Value);

            if (update.LoadedModels != null && update.LoadedModels.Count > 0)
            {
                server.LoadedModels = string.Join(",", update.LoadedModels);
            }

            if (update.DetectedContextWindow.HasValue)
                server.DetectedContextWindow = update.DetectedContextWindow.Value;
            if (update.ContextWindowSource != null)
                server.ContextWindowSource = update.ContextWindowSource;

            server.LastHealthCheck = DateTime.UtcNow;
            server.UpdatedAt = DateTime.UtcNow;
            updatedCount++;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogDebug("Batch health update complete: Updated {UpdatedCount}/{TotalCount} server(s)", updatedCount, healthUpdates.Count);

        return updatedCount;
    }

    public async Task<LlmServer> ToggleServerMaintenanceModeAsync(int id, CancellationToken cancellationToken = default)
    {
        var server = await _context.LlmServers
            .Include(s => s.ModelConfigs)
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken);

        if (server == null)
        {
            throw new KeyNotFoundException($"LLM server with ID {id} not found");
        }

        if (server.HealthStatus == LlmServerHealthStatus.Maintenance)
        {
            server.HealthStatus = LlmServerHealthStatus.Unknown;
            _logger.LogInformation("LLM server {Id} ({Name}) removed from maintenance mode", id, server.Name);
        }
        else
        {
            server.HealthStatus = LlmServerHealthStatus.Maintenance;
            _logger.LogInformation("LLM server {Id} ({Name}) placed in maintenance mode", id, server.Name);
        }

        server.UpdatedAt = DateTime.UtcNow;

        var entry = _context.Entry(server);
        if (entry.State == EntityState.Detached)
        {
            _context.LlmServers.Update(server);
        }
        else
        {
            entry.State = EntityState.Modified;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return server;
    }

    public async Task<List<LlmServer>> AddDiscoveredServersAsync(List<AddDiscoveredServerRequest> servers, CancellationToken cancellationToken = default)
    {
        var addedServers = new List<LlmServer>();

        foreach (var serverRequest in servers)
        {
            var existingServer = await _context.LlmServers
                .FirstOrDefaultAsync(s => s.Url.ToLower() == serverRequest.Url.ToLower(), cancellationToken);

            if (existingServer != null)
            {
                _logger.LogInformation("Server {Url} already exists, skipping", serverRequest.Url);
                continue;
            }

            var server = new LlmServer
            {
                Name = serverRequest.Name ?? $"Discovered: {serverRequest.Url}",
                Url = serverRequest.Url.TrimEnd('/'),
                Priority = serverRequest.Priority ?? 10,
                Weight = serverRequest.Weight ?? 100,
                MaxConcurrentRequests = 5,
                IsEnabled = true,
                HealthStatus = LlmServerHealthStatus.Unknown,
                Tags = serverRequest.Tags ?? "discovered,auto",
                Notes = $"Auto-discovered. Version: {serverRequest.ServerVersion ?? "unknown"}. Models: {string.Join(", ", serverRequest.AvailableModels ?? new List<string>())}",
                LoadedModels = string.Join(",", serverRequest.AvailableModels ?? new List<string>()),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _context.LlmServers.Add(server);
            addedServers.Add(server);
        }

        if (addedServers.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Added {Count} discovered servers", addedServers.Count);
        }

        return addedServers;
    }
}
