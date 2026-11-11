using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Configuration;
using SailNexus.Services.Audit;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Process-wide per-instance locks and shared side-effect plumbing carved
/// out of the former <c>ManagedLlmOrchestrator</c> god-class (T-0688
/// wave-0). The four narrow services
/// (<see cref="IManagedLlmInstanceManager"/>, <see cref="IManagedLlmLifecycle"/>,
/// <see cref="IManagedLlmKeyManager"/>, <see cref="IManagedLlmHealthProbe"/>)
/// all need these utilities but none of them owns them.
/// </summary>
internal static class ManagedLlmLocks
{
    // Per-instance lifecycle lock — prevents two concurrent Start/Stop/Restart
    // calls on the same instance from racing.
    public static readonly ConcurrentDictionary<int, SemaphoreSlim> InstanceLocks = new();

    public static SemaphoreSlim GetLock(int instanceId) =>
        InstanceLocks.GetOrAdd(instanceId, _ => new SemaphoreSlim(1, 1));
}

/// <summary>
/// Audit / Python-reload-webhook / autoconfig / runtime-resolution helpers
/// shared across the four orchestrator slices. Instantiated per narrow
/// service so each owns its own logger but routes through one code path
/// to keep behavior identical to the original god-class.
/// </summary>
internal sealed class ManagedLlmOrchestratorShared
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerRuntimeFactory _runtimeFactory;
    private readonly ILogger _logger;

    public ManagedLlmOrchestratorShared(
        IServiceScopeFactory scopeFactory,
        IDockerRuntimeFactory runtimeFactory,
        ILogger logger)
    {
        _scopeFactory = scopeFactory;
        _runtimeFactory = runtimeFactory;
        _logger = logger;
    }

    /// <summary>
    /// Resolve the acting user-id for audit logging. Prefers ASP.NET Identity's
    /// NameIdentifier claim, then "sub", then name; falls back to a synthetic
    /// "system:managed-llm" sentinel when there is no HttpContext (background
    /// job, hosted service, integration test). Container spawn/stop/delete is
    /// root-equivalent on the host (see CLAUDE.md security model) so every
    /// invocation must produce an AdminAudit row regardless of caller.
    /// </summary>
    private string ResolveActorUserId(IServiceProvider sp)
    {
        try
        {
            var accessor = sp.GetService<IHttpContextAccessor>();
            var user = accessor?.HttpContext?.User;
            if (user?.Identity?.IsAuthenticated == true)
            {
                var id = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                      ?? user.FindFirst("sub")?.Value
                      ?? user.FindFirst("email")?.Value
                      ?? user.Identity.Name;
                if (!string.IsNullOrWhiteSpace(id)) return id!;
            }
        }
        catch (Exception ex) { _logger.LogWarning(ex, "Audit trail resolution failed — proceeding with operation"); }
        return "system:managed-llm";
    }

    /// <summary>
    /// Best-effort audit-log writer for managed-LLM lifecycle actions
    /// (spawn / stop / restart / delete / api-key rotation / create / update).
    /// Failures are swallowed and logged at debug — the orchestrator action
    /// itself must succeed even if the audit table is offline. Every row
    /// records the actor user-id, instance id, model name, action, and
    /// timestamp (set by AdminAuditMap).
    /// </summary>
    public async Task WriteAuditAsync(
        IServiceProvider sp,
        string action,
        int instanceId,
        string instanceName,
        string? modelName,
        string extraDetails = "")
    {
        try
        {
            var audit = sp.GetService<IAuditTrailService>();
            if (audit is null) return;
            var actor = ResolveActorUserId(sp);
            var details =
                $"instance={instanceId} name={instanceName} model={modelName ?? "-"}"
                + (string.IsNullOrEmpty(extraDetails) ? "" : " " + extraDetails);
            await audit.LogActionAsync(
                action: action,
                entityType: nameof(ManagedLlmInstance),
                entityId: instanceId,
                userId: actor,
                oldValues: null!,
                newValues: null!,
                details: details);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc,
                "Audit log write failed for {Action} on instance {Id} (non-fatal)",
                action, instanceId);
        }
    }

    /// <summary>
    /// Fire the Python config-reload webhook so the scraper's router picks
    /// up our LlmServer IsEnabled / URL / context changes within seconds
    /// instead of waiting up to 60s for its next poll cycle.
    ///
    /// Resolved through a fresh scope (not constructor-injected) because
    /// <see cref="IPythonConfigReloadNotifier"/> resolution mirrors the
    /// pattern these services already use for other scoped deps. Fire-and-
    /// forget; failures are logged at debug level. Python's own polling is
    /// the fallback if the webhook misses.
    /// </summary>
    public void FirePythonReloadWebhook(string reason)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var notifier = scope.ServiceProvider.GetService<IPythonConfigReloadNotifier>();
                if (notifier is null)
                {
                    _logger.LogDebug(
                        "Python reload webhook skipped ({Reason}): IPythonConfigReloadNotifier not resolvable",
                        reason);
                    return;
                }
                await notifier.NotifyPythonServiceConfigReloadAsync();
                _logger.LogDebug("Python reload webhook fired ({Reason})", reason);
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc,
                    "Python reload webhook fire-and-forget failed ({Reason})", reason);
            }
        });
    }

    /// <summary>
    /// Fire a background pass of auto-config after a managed instance reaches
    /// Running state. Fills any missing text/embedding/vision route assignments
    /// that a newly-available managed instance should satisfy, without blocking
    /// the spawn path.
    /// </summary>
    public void FireAutoConfigureInBackground(string reason)
    {
        _ = Task.Run(async () =>
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var autoConfig = scope.ServiceProvider
                    .GetService<SailNexus.Services.Configuration.ILlmModelAutoConfigurator>();
                if (autoConfig is null)
                {
                    _logger.LogDebug(
                        "Auto-configure skipped ({Reason}): ILlmModelAutoConfigurator not resolvable",
                        reason);
                    return;
                }
                var result = await autoConfig.AutoConfigureAsync(forceUpdate: false);
                _logger.LogInformation(
                    "Auto-configure post-start ({Reason}): success={Success} text={Text} embedding={Embed} vision={Vision}",
                    reason, result.Success, result.SelectedTextModel ?? "-", result.SelectedEmbeddingModel ?? "-", result.SelectedVisionModel ?? "-");
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "Auto-configure fire-and-forget failed ({Reason})", reason);
            }
        });
    }

    /// <summary>
    /// Return the filenames the instance needs on the target engine that
    /// aren't yet Present. Empty list means all-ready.
    /// </summary>
    public static async Task<List<string>> FindMissingModelsOnEngineAsync(
        SailboatNexusContext db,
        ManagedLlmInstance instance,
        int engineId,
        CancellationToken ct)
    {
        var needed = new List<(int FileId, string FileName)>
        {
            (instance.LlmModelFileId, instance.LlmModelFile.FileName),
        };
        if (instance.MmprojModelFileId.HasValue && instance.MmprojModelFile is not null)
        {
            needed.Add((instance.MmprojModelFileId.Value, instance.MmprojModelFile.FileName));
        }

        var presenceByFile = await db.ModelFileEnginePresences
            .Where(p => p.EngineId == engineId && needed.Select(n => n.FileId).Contains(p.ModelFileId))
            .ToDictionaryAsync(p => p.ModelFileId, p => p.Status, ct);

        var missing = new List<string>();
        foreach (var (fileId, fileName) in needed)
        {
            if (!presenceByFile.TryGetValue(fileId, out var status) || status != ModelFilePresenceStatus.Present)
                missing.Add(fileName);
        }
        return missing;
    }
}
