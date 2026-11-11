using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Reconciles the DB mirror of managed-LLM state against the actual Docker
/// Engine reality. Runs on an interval; marks crashed containers, reaps
/// orphans (labeled managed but with no DB row), and samples live stats
/// for broadcast to the admin UI.
/// </summary>
public class ManagedLlmReconcilerHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerSetup _defaultSetup;
    private readonly IDockerContainerInventory _defaultInventory;
    private readonly IDockerContainerLifecycle _defaultLifecycle;
    private readonly IDockerRuntimeFactory _runtimeFactory;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly IBootGate _bootGate;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger<ManagedLlmReconcilerHostedService> _logger;
    private readonly IHttpClientFactory _httpFactory;

    // Auto-recovery tracker: instance id → (attempt count, next attempt time).
    // Reset when an instance transitions back to Running.
    private readonly Dictionary<int, (int Attempts, DateTime NextAttempt)> _recovery = new();
    private const int MaxAutoRecoveryAttempts = 5;

    public ManagedLlmReconcilerHostedService(
        IServiceScopeFactory scopeFactory,
        IDockerSetup defaultSetup,
        IDockerContainerInventory defaultInventory,
        IDockerContainerLifecycle defaultLifecycle,
        IDockerRuntimeFactory runtimeFactory,
        IManagedLlmBroadcaster broadcaster,
        IBootGate bootGate,
        IOptions<ManagedLlmOptions> options,
        IHttpClientFactory httpFactory,
        ILogger<ManagedLlmReconcilerHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _defaultSetup = defaultSetup;
        _defaultInventory = defaultInventory;
        _defaultLifecycle = defaultLifecycle;
        _runtimeFactory = runtimeFactory;
        _broadcaster = broadcaster;
        _bootGate = bootGate;
        _options = options.Value;
        _httpFactory = httpFactory;
        _logger = logger;
    }

    /// <summary>
    /// Fire the adoption-complete boot signal. Idempotent (IBootGate's
    /// underlying TaskCompletionSource ignores duplicate sets).
    /// </summary>
    private void SignalAdoptionComplete() =>
        _bootGate.Signal(BootSignals.ManagedLlmAdoption);

    private static TimeSpan BackoffFor(int attempt) =>
        TimeSpan.FromSeconds(Math.Min(480, 30 * Math.Pow(2, attempt)));

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            // Unblock anything awaiting adoption OR initial reconcile so we
            // don't deadlock the auto-start service, idle reaper, or
            // /api/health/boot phase when the feature is disabled. Nothing
            // to reconcile → reconciliation is trivially complete.
            SignalAdoptionComplete();
            _bootGate.Signal(BootSignals.ManagedLlmInitialReconcile);
            _logger.LogInformation("Managed LLM runtime disabled via config — reconciler exiting");
            return;
        }

        // Delay initial run so app can finish boot
        try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
        catch (OperationCanceledException)
        {
            SignalAdoptionComplete();
            _bootGate.Signal(BootSignals.ManagedLlmInitialReconcile);
            return;
        }

        // Startup adoption pass: reconcile the DB mirror against whatever the
        // Docker daemon(s) currently hold BEFORE the auto-start service kicks
        // off any new containers. Orphan containers with RestartPolicy=
        // UnlessStopped survive backend restarts — without this pass, AutoStart
        // tries to CreateContainer with a name that's already in use.
        try
        {
            if (await _defaultSetup.IsAvailableAsync(stoppingToken))
            {
                await AdoptOrphansAsync(stoppingToken);
            }
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "Reconciler startup adoption pass failed — proceeding anyway");
        }
        finally { SignalAdoptionComplete(); }

        var firstSteadyStateSweepDone = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await _defaultSetup.IsAvailableAsync(stoppingToken))
                {
                    await ReconcileAsync(stoppingToken);
                }
            }
            catch (Exception exc)
            {
                _logger.LogError(exc, "Managed LLM reconciler cycle failed");
            }
            finally
            {
                // Fire the "initial reconcile completed" signal exactly once,
                // after the FIRST steady-state pass — even if that pass threw
                // (it gathered as much state as it could). The idle reaper
                // waits on this signal so its first sweep operates on
                // post-reconcile DB state rather than stale Status=Running
                // rows from a previous boot.
                if (!firstSteadyStateSweepDone)
                {
                    firstSteadyStateSweepDone = true;
                    _bootGate.Signal(BootSignals.ManagedLlmInitialReconcile);
                }
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(Math.Max(5, _options.ReconcilerIntervalSeconds)), stoppingToken);
            }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task ReconcileAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var lifecycle = scope.ServiceProvider.GetRequiredService<IManagedLlmLifecycle>();

        // Attempt auto-recovery for any instance in Crashed state whose
        // backoff window has elapsed. Admin can always manually restart via
        // the UI — this just covers transient container crashes (OOM kill,
        // docker daemon restart, etc).
        await AttemptCrashedRecoveryAsync(db, lifecycle, ct);

        var dbInstances = await db.ManagedLlmInstances.ToListAsync(ct);

        // W4-14: keep engineIdByContainer so the orphan-prune at the end of
        // this method can call the originating engine's runtime instead of
        // defaulting to the local engine (which would fail to find / prune
        // containers that live on a remote DockerEngine).
        var (byInstanceId, reachableEngineIds, engineIdByContainer) = await ScanAllEnginesAsync(db, ct);

        foreach (var instance in dbInstances)
        {
            // Instance's engine was unreachable this cycle — we have no
            // ground-truth to compare against, so leave its status untouched.
            // Flipping to Crashed on every missed reconcile cycle would spam
            // auto-recovery attempts against a dead engine.
            var instanceEngineKey = (int?)instance.EngineId;
            if (!reachableEngineIds.Contains(instanceEngineKey)
                && !(instanceEngineKey is null && reachableEngineIds.Contains(null)))
            {
                continue;
            }

            byInstanceId.TryGetValue(instance.Id, out var container);

            if (container is null)
            {
                // Don't race the orchestrator. During Start, the DB is flipped
                // to Starting BEFORE the container is created — image pull,
                // network ensure, volume ensure, and CreateContainerAsync all
                // run between the "Starting" save and ContainerId being set.
                // A naive "Status==Starting && no container → Crashed" check
                // will misfire in the middle of a perfectly healthy Start.
                //
                // Guard rules:
                //   1. Status=Starting AND ContainerId is null → orchestrator
                //      hasn't placed a container yet, skip.
                //   2. Status=Starting AND ContainerId set but recently
                //      updated (< 3 min) → orchestrator is still in its
                //      readiness wait; skip.
                //   3. Otherwise, it truly died.
                if (instance.Status == ManagedInstanceStatus.Starting)
                {
                    if (string.IsNullOrEmpty(instance.ContainerId))
                    {
                        // Orchestrator still pre-create. Give it space.
                        continue;
                    }
                    var age = DateTime.UtcNow - instance.UpdatedAt;
                    if (age < TimeSpan.FromMinutes(3))
                    {
                        // Still inside orchestrator's readiness window.
                        continue;
                    }
                }

                if (instance.Status == ManagedInstanceStatus.Running
                    || instance.Status == ManagedInstanceStatus.Starting)
                {
                    _logger.LogWarning(
                        "Instance {Id} ({Name}) marked {Status} in DB but container is gone — flipping to Crashed",
                        instance.Id, instance.Name, instance.Status);
                    instance.Status = ManagedInstanceStatus.Crashed;
                    instance.LastError = "Container disappeared out-of-band.";
                    instance.ContainerId = null;
                    instance.UpdatedAt = DateTime.UtcNow;

                    // Route traffic away from this dead instance.
                    var orphanServer = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
                    if (orphanServer is not null && orphanServer.IsEnabled)
                    {
                        orphanServer.IsEnabled = false;
                        orphanServer.HealthStatus = Models.Configuration.LlmServerHealthStatus.Offline;
                        orphanServer.UpdatedAt = DateTime.UtcNow;
                    }

                    await db.SaveChangesAsync(ct);
                    await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);

                    // Schedule an auto-recovery attempt. First retry happens
                    // after the initial backoff (30s); subsequent crashes
                    // grow the wait up to ~8 min.
                    if (!_recovery.TryGetValue(instance.Id, out var recoveryState))
                    {
                        recoveryState = (0, DateTime.UtcNow);
                    }
                    _recovery[instance.Id] = (recoveryState.Attempts, DateTime.UtcNow + BackoffFor(recoveryState.Attempts));
                }
                continue;
            }

            // Keep containerId in sync with reality
            if (instance.ContainerId != container.ID)
            {
                instance.ContainerId = container.ID;
                instance.UpdatedAt = DateTime.UtcNow;
            }

            var state = container.State?.ToLowerInvariant() ?? "";
            var newStatus = state switch
            {
                "running" => ManagedInstanceStatus.Running,
                "restarting" => ManagedInstanceStatus.Starting,
                "created" => ManagedInstanceStatus.Stopped,
                "paused" => ManagedInstanceStatus.Stopped,
                "exited" or "dead" => instance.Status == ManagedInstanceStatus.Stopping
                    ? ManagedInstanceStatus.Stopped
                    : ManagedInstanceStatus.Crashed,
                _ => instance.Status
            };

            if (newStatus != instance.Status)
            {
                _logger.LogInformation(
                    "Reconciled instance {Id} {From} → {To} (docker state={State})",
                    instance.Id, instance.Status, newStatus, state);
                instance.Status = newStatus;
                instance.UpdatedAt = DateTime.UtcNow;
                if (newStatus == ManagedInstanceStatus.Running)
                {
                    // Recovery transitioned us back to healthy — wipe the stale
                    // "Container disappeared out-of-band" style message so the
                    // admin UI doesn't keep showing a red error strip on a
                    // currently-Running row.
                    instance.LastError = null;
                    _recovery.Remove(instance.Id);
                }
                await db.SaveChangesAsync(ct);
                await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);
            }

            // Sample live stats for running containers — Docker stats for CPU/mem,
            // llama-server /slots for active slots + queue depth. Both get written
            // to the LlmServer row so the admin UI load columns actually reflect
            // reality instead of sitting at "—".
            if (instance.Status == ManagedInstanceStatus.Running)
            {
                double cpu = 0;
                long mem = 0;
                try
                {
                    // Stats must come from the container's actual host, not
                    // always the default socket — remote-engine instances
                    // would otherwise return "container not found."
                    var statsInventory = await _runtimeFactory.GetContainerInventoryAsync(instance.EngineId, ct);
                    var stats = await statsInventory.SampleStatsAsync(container.ID, ct);
                    if (stats != null)
                    {
                        cpu = CalculateCpuPercent(stats);
                        mem = (long)(stats.MemoryStats?.Usage ?? 0);
                        await _broadcaster.InstanceStatsAsync(instance.Id, cpu, mem, ct);
                    }
                }
                catch (Exception exc)
                {
                    _logger.LogDebug(exc, "Stats sample failed for instance {Id}", instance.Id);
                }

                await EnrichServerMetricsAsync(db, instance, cpu, mem, ct);
            }
        }

        // Orphan containers — labeled managed but no matching DB row. The
        // admin explicitly deleted the instance, so the container is stale
        // state that must be removed (not just logged). Without cleanup here,
        // the published host port stays occupied and the next Create on that
        // port fails with a collision.
        var dbIds = dbInstances.Select(i => i.Id).ToHashSet();
        foreach (var (id, container) in byInstanceId)
        {
            if (dbIds.Contains(id)) continue;
            try
            {
                // W4-14: route the remove call through the engine that
                // originally listed the container. Was a placeholder query
                // ("WHERE e.Id == 0") that always resolved to null → local
                // engine, leaving orphans on remote DockerEngine entries
                // forever.
                engineIdByContainer.TryGetValue(container.ID, out var originEngineId);
                var orphanLifecycle = await _runtimeFactory.GetContainerLifecycleAsync(originEngineId, ct);
                await orphanLifecycle.RemoveAsync(container.ID, force: true, ct);
                _logger.LogWarning(
                    "Pruned orphan managed container {Container} (instance-id={Id}, engine={Engine}) with no DB row",
                    container.ID[..12], id, originEngineId?.ToString() ?? "default");
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                    "Failed to prune orphan managed container {Container} (instance-id={Id})",
                    container.ID[..12], id);
            }
        }
    }

    /// <summary>
    /// List managed containers from every configured engine and group them
    /// by the DB instance-id label. Shared between the steady-state
    /// reconcile pass and the startup adoption pass.
    /// </summary>
    private async Task<(Dictionary<int, Docker.DotNet.Models.ContainerListResponse> ByInstanceId,
                        HashSet<int?> ReachableEngineIds,
                        Dictionary<string, int?> EngineIdByContainerId)> ScanAllEnginesAsync(
        SailboatNexusContext db, CancellationToken ct)
    {
        var engineIds = await db.DockerEngines.Select(e => (int?)e.Id).ToListAsync(ct);
        if (engineIds.Count == 0) engineIds.Add(null); // no engine rows yet → just the default

        var byInstanceId = new Dictionary<int, Docker.DotNet.Models.ContainerListResponse>();
        var reachableEngineIds = new HashSet<int?>();
        var engineIdByContainerId = new Dictionary<string, int?>();
        foreach (var engineId in engineIds)
        {
            IDockerSetup setup;
            IDockerContainerInventory inventory;
            try
            {
                setup = await _runtimeFactory.GetSetupAsync(engineId, ct);
                inventory = await _runtimeFactory.GetContainerInventoryAsync(engineId, ct);
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "Reconciler could not resolve runtime for engine {Id}", engineId);
                continue;
            }

            if (!await setup.IsAvailableAsync(ct))
            {
                _logger.LogDebug("Engine {Id} not reachable this cycle — skipping its containers", engineId);
                continue;
            }
            reachableEngineIds.Add(engineId);

            IReadOnlyList<Docker.DotNet.Models.ContainerListResponse> containers;
            try { containers = await inventory.ListManagedAsync(ct); }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "ListManagedAsync failed on engine {Id}", engineId);
                continue;
            }

            foreach (var c in containers)
            {
                // Several stacks (dev, test, each E2E shard) share this
                // daemon and each numbers its instances from 1. A container
                // from another stack is invisible to this reconciler: never
                // adopted into our DB row of the same id, never pruned as
                // an orphan, never force-removed as stale.
                if (!ManagedLlmHelpers.BelongsToStack(c.Labels, _options))
                {
                    continue;
                }
                engineIdByContainerId[c.ID] = engineId;
                if (c.Labels != null &&
                    c.Labels.TryGetValue(DockerEngineClient.InstanceIdLabel, out var idStr) &&
                    int.TryParse(idStr, out var id))
                {
                    byInstanceId[id] = c;
                }
                else
                {
                    _logger.LogDebug("Managed container {Id} has no instance-id label — leaving alone", c.ID[..12]);
                }
            }
        }

        return (byInstanceId, reachableEngineIds, engineIdByContainerId);
    }

    /// <summary>
    /// Runs ONCE at startup, before AutoStart can fire StartAsync. Three outcomes
    /// per managed container found on any engine:
    ///   - Container RUNNING + DB instance exists → adopt: sync ContainerId,
    ///     flip Status=Running, enable LlmServer, fire the Python reload hook.
    ///   - Container EXITED/DEAD/CREATED + DB instance exists → remove the
    ///     stale container so AutoStart's CreateContainerAsync doesn't hit a
    ///     name collision; leave DB Status alone (AutoStart will restart it
    ///     if Stopped).
    ///   - Container has a label but no DB row → remove (instance was deleted).
    /// </summary>
    public async Task AdoptOrphansAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var (byInstanceId, _, engineIdByContainer) = await ScanAllEnginesAsync(db, ct);

        var dbInstances = await db.ManagedLlmInstances.ToListAsync(ct);
        var dbIds = dbInstances.Select(i => i.Id).ToHashSet();

        IManagedLlmHealthProbe? healthProbe = null;
        try { healthProbe = scope.ServiceProvider.GetService<IManagedLlmHealthProbe>(); }
        catch (Exception ex) { _logger.LogWarning(ex, "Optional probe failed during reconciliation"); }

        // Coalesce the Python reload webhook — fire at MOST once per
        // adoption pass instead of once per adopted instance. Prevents
        // 3 × retry × N instances of wasted HTTP + ERR log noise during
        // cold boot when Python isn't up yet.
        var anyAdoption = false;

        foreach (var inst in dbInstances)
        {
            try
            {
                if (!byInstanceId.TryGetValue(inst.Id, out var container))
                {
                    // DB row exists, no container present anywhere on any
                    // engine. Two ways this happens:
                    //
                    //   (a) Operator-stopped instance — Status=Stopped, the
                    //       container was removed, nothing to reconcile. Skip.
                    //   (b) The container was force-removed out-of-band
                    //       between sessions (e.g. `docker rm -f` from the
                    //       host, or a crashed backend that never got to
                    //       persist the Stopped transition). DB still says
                    //       Running / Starting / Failed / Crashed with a
                    //       LastStartedAt from the previous boot. If we
                    //       leave it like that, the idle reaper sees
                    //       Status=Running + ancient LastStartedAt and tries
                    //       to stop a container that doesn't exist (which
                    //       fails noisily) AND the auto-start service skips
                    //       it (because it filters on Status=Stopped).
                    //
                    // Reset case (b) to Stopped with LastStartedAt=null and
                    // LastError preserved as a forensic breadcrumb. AutoStart
                    // then picks it up on its first pass and the idle reaper
                    // has no Running row to act on.
                    if (inst.Status is ManagedInstanceStatus.Running
                                     or ManagedInstanceStatus.Starting
                                     or ManagedInstanceStatus.Failed
                                     or ManagedInstanceStatus.Crashed)
                    {
                        _logger.LogInformation(
                            "Adoption: instance {Id} ({Name}) was {Status} in DB but no container exists — resetting to Stopped",
                            inst.Id, inst.Name, inst.Status);
                        inst.Status = ManagedInstanceStatus.Stopped;
                        inst.ContainerId = null;
                        inst.LastStartedAt = null;
                        inst.LastError = inst.LastError ?? "Container missing at boot — reset by reconciler adoption pass.";
                        inst.UpdatedAt = DateTime.UtcNow;
                        await db.SaveChangesAsync(ct);
                    }
                    continue;
                }

                if (inst.ContainerId != container.ID)
                {
                    inst.ContainerId = container.ID;
                    inst.UpdatedAt = DateTime.UtcNow;
                }

                var state = container.State?.ToLowerInvariant() ?? "";

                switch (state)
                {
                    case "running":
                        anyAdoption |= await TryAdoptRunningAsync(db, inst, container, healthProbe, ct);
                        break;

                    case "restarting":
                        // Docker is mid-restart. Let the steady-state reconciler
                        // pick it up on its next tick when the state settles.
                        _logger.LogInformation(
                            "Instance {Id} container is restarting — deferring to next reconcile cycle",
                            inst.Id);
                        break;

                    case "paused":
                    case "exited":
                    case "dead":
                    case "created":
                    {
                        // Remove via the correct per-engine runtime so remote-
                        // engine orphans are actually cleaned up.
                        var staleLifecycle = await _runtimeFactory.GetContainerLifecycleAsync(inst.EngineId, ct);
                        await staleLifecycle.RemoveAsync(container.ID, force: true, ct);
                        _logger.LogInformation(
                            "Removed stale {State} container {Container} for instance {Id} ({Name})",
                            state, container.ID[..12], inst.Id, inst.Name);
                        inst.ContainerId = null;
                        // If the DB still shows Running/Starting from a prior
                        // session, reset to Stopped so AutoStart will pick it
                        // up immediately instead of waiting for the Reconcile
                        // cycle to flip it to Crashed and trigger bounded
                        // auto-recovery. Operator-disabled instances are still
                        // respected by AutoStart via LlmServer.OperatorEnabled.
                        if (inst.Status == ManagedInstanceStatus.Running
                            || inst.Status == ManagedInstanceStatus.Starting
                            || inst.Status == ManagedInstanceStatus.Failed
                            || inst.Status == ManagedInstanceStatus.Crashed)
                        {
                            inst.Status = ManagedInstanceStatus.Stopped;
                            inst.LastError = null;
                        }
                        inst.UpdatedAt = DateTime.UtcNow;
                        await db.SaveChangesAsync(ct);
                        break;
                    }

                    default:
                        _logger.LogDebug(
                            "Instance {Id} container is in unrecognized state '{State}' — leaving alone",
                            inst.Id, state);
                        break;
                }
            }
            catch (Exception exc)
            {
                // One bad instance must not abort the whole adoption pass —
                // the other managed servers still need their turn.
                _logger.LogWarning(exc,
                    "Adoption step failed for instance {Id} ({Name}); continuing with remaining instances",
                    inst.Id, inst.Name);
            }
        }

        // Containers labeled managed but pointing at a DB instance that no
        // longer exists — remove via the ORIGINATING engine's runtime.
        foreach (var (id, c) in byInstanceId)
        {
            if (dbIds.Contains(id)) continue;
            try
            {
                engineIdByContainer.TryGetValue(c.ID, out var originEngineId);
                var deletedLifecycle = await _runtimeFactory.GetContainerLifecycleAsync(originEngineId, ct);
                await deletedLifecycle.RemoveAsync(c.ID, force: true, ct);
                _logger.LogInformation(
                    "Removed orphan container {Container} for deleted instance {Id} (engine {Engine})",
                    c.ID[..12], id, originEngineId?.ToString() ?? "default");
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                    "Failed to remove orphan container {Container} for deleted instance {Id}",
                    c.ID[..12], id);
            }
        }

        // Fire the Python reload webhook exactly once, and only when at
        // least one actual adoption happened. The webhook itself short-
        // circuits when Python is unreachable — see I4.
        if (anyAdoption)
        {
            try
            {
                var notifier = scope.ServiceProvider.GetService<IPythonConfigReloadNotifier>();
                if (notifier is not null)
                {
                    _ = notifier.NotifyPythonServiceConfigReloadAsync();
                }
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "Post-adoption Python reload webhook scheduling failed");
            }
        }
    }

    /// <summary>
    /// Adopt a container Docker reports as "running" into the DB mirror.
    /// Returns true when an adoption actually happened (caller uses this
    /// to coalesce the Python reload webhook). Does NOT throw — any
    /// exception propagates up to the caller's per-instance try/catch.
    /// </summary>
    private async Task<bool> TryAdoptRunningAsync(
        SailboatNexusContext db,
        Models.Configuration.ManagedLlmInstance inst,
        Docker.DotNet.Models.ContainerListResponse container,
        IManagedLlmHealthProbe? healthProbe,
        CancellationToken ct)
    {
        if (inst.Status == ManagedInstanceStatus.Running) return false;

        // Drift detection: does the running container still reflect the
        // current DB config? If not, surface it via LastError so the UI
        // prompts for a restart — but we still adopt (a stale-config
        // container is still serving traffic; the admin decides when to
        // restart).
        var expectedFingerprint = ManagedLlmHelpers.ComputeConfigFingerprint(inst);
        container.Labels.TryGetValue(ManagedLlmHelpers.ConfigFingerprintLabel, out var actualFingerprint);
        var driftDetected =
            !string.IsNullOrEmpty(actualFingerprint) &&
            !string.Equals(actualFingerprint, expectedFingerprint, StringComparison.Ordinal);

        // Liveness probe — Docker says Running but llama-server might be
        // hung internally. Skip the probe for remote-engine instances
        // since the container name doesn't resolve from here.
        if (!inst.EngineId.HasValue && healthProbe is not null)
        {
            var server = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == inst.LlmServerId, ct);
            var containerName = container.Names?.FirstOrDefault()?.TrimStart('/')
                             ?? ManagedLlmHelpers.BuildContainerName(_options, inst.Id, inst.Name);
            var alive = await healthProbe.ProbeReadyOnceAsync(
                containerName, inst.HostPort, server?.ApiKey, TimeSpan.FromSeconds(2), ct);
            if (!alive)
            {
                _logger.LogWarning(
                    "Container {Container} for instance {Id} ({Name}) is docker=running but /v1/models is unresponsive — marking Crashed",
                    container.ID[..12], inst.Id, inst.Name);
                inst.Status = ManagedInstanceStatus.Crashed;
                inst.LastError = "Container running but HTTP endpoint unresponsive.";
                inst.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                await _broadcaster.InstanceStatusChangedAsync(inst, ct: ct);
                return false;
            }
        }

        _logger.LogInformation(
            "Adopting orphan running container {Container} for instance {Id} ({Name}){Drift}",
            container.ID[..12], inst.Id, inst.Name,
            driftDetected ? " — CONFIG DRIFT (restart to apply)" : "");

        inst.Status = ManagedInstanceStatus.Running;
        inst.LastStartedAt ??= DateTime.UtcNow;
        inst.LastError = driftDetected
            ? "Config changed since this container was started — restart to apply."
            : null;

        var freshServer = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == inst.LlmServerId, ct);
        if (freshServer is not null)
        {
            if (!freshServer.IsEnabled)
            {
                freshServer.IsEnabled = true;
                freshServer.HealthStatus = LlmServerHealthStatus.Healthy;
            }
            freshServer.DetectedContextWindow = inst.ContextSize;
            freshServer.ContextWindowSource = "managed_launch_args";
            freshServer.UpdatedAt = DateTime.UtcNow;
        }

        await db.SaveChangesAsync(ct);
        await _broadcaster.InstanceStatusChangedAsync(inst, ct: ct);
        return true;
    }

    private async Task AttemptCrashedRecoveryAsync(
        SailboatNexusContext db,
        IManagedLlmLifecycle lifecycle,
        CancellationToken ct)
    {
        if (_recovery.Count == 0) return;

        // Snapshot so we can mutate the dict inside the loop
        var due = _recovery
            .Where(kvp => kvp.Value.NextAttempt <= DateTime.UtcNow)
            .Select(kvp => kvp.Key)
            .ToList();

        if (due.Count == 0) return;

        foreach (var id in due)
        {
            var instance = await db.ManagedLlmInstances.FirstOrDefaultAsync(i => i.Id == id, ct);
            if (instance is null || instance.Status != ManagedInstanceStatus.Crashed)
            {
                _recovery.Remove(id);
                continue;
            }

            var (attempts, _) = _recovery[id];
            if (attempts >= MaxAutoRecoveryAttempts)
            {
                _logger.LogWarning(
                    "Instance {Id} ({Name}) exhausted auto-recovery after {Attempts} attempts. " +
                    "Admin must manually restart via Runtime tab.",
                    instance.Id, instance.Name, attempts);
                _recovery.Remove(id);
                continue;
            }

            try
            {
                _logger.LogInformation(
                    "Auto-recovering instance {Id} ({Name}) — attempt {Attempt}/{Max}",
                    instance.Id, instance.Name, attempts + 1, MaxAutoRecoveryAttempts);
                await lifecycle.StartAsync(id, ct);

                // Schedule the next retry slot in case this Start also fails.
                // If the Start succeeds, the Running transition above clears
                // the tracker entirely.
                _recovery[id] = (attempts + 1, DateTime.UtcNow + BackoffFor(attempts + 1));
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                    "Auto-recovery StartAsync failed for instance {Id} on attempt {Attempt}",
                    id, attempts + 1);
                _recovery[id] = (attempts + 1, DateTime.UtcNow + BackoffFor(attempts + 1));
            }
        }
    }

    /// <summary>
    /// Pull live telemetry from llama-server's /slots endpoint and write it
    /// to the LlmServer row so the Admin UI shows real CPU%, memory, queue
    /// depth, response time instead of "—". Best-effort: network errors are
    /// logged at debug and we move on.
    /// </summary>
    private async Task EnrichServerMetricsAsync(
        SailboatNexusContext db,
        ManagedLlmInstance instance,
        double cpuPercent,
        long memBytes,
        CancellationToken ct)
    {
        var server = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
        if (server is null) return;

        // CPU/mem from Docker stats (container-scoped, not host).
        server.LastCpuPercent = Math.Min(100, Math.Round(cpuPercent, 2));
        var memMb = memBytes / 1024.0 / 1024.0;
        // Memory % is relative to instance's MemoryLimitBytes if set, else skip.
        if (instance.MemoryLimitBytes > 0)
        {
            server.LastMemoryPercent = Math.Min(100, Math.Round(
                (double)memBytes / instance.MemoryLimitBytes * 100, 2));
        }

        // /slots gives us active slot count + task info.
        try
        {
            var client = _httpFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(3);
            using var slotsReq = new HttpRequestMessage(HttpMethod.Get, $"{server.Url.TrimEnd('/')}/slots");
            if (!string.IsNullOrEmpty(server.ApiKey))
            {
                slotsReq.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", server.ApiKey);
            }
            using var resp = await client.SendAsync(slotsReq, ct);
            if (resp.IsSuccessStatusCode)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                var json = await resp.Content.ReadAsStringAsync(ct);
                sw.Stop();
                server.LastResponseTimeMs = sw.ElapsedMilliseconds;

                using var doc = System.Text.Json.JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
                {
                    var active = 0;
                    foreach (var slot in doc.RootElement.EnumerateArray())
                    {
                        // llama-server encodes state as integer; 0 = idle, >0 = busy.
                        if (slot.TryGetProperty("state", out var s) && s.TryGetInt32(out var state) && state != 0)
                            active++;
                    }
                    server.HealthStatus = LlmServerHealthStatus.Healthy;
                }
            }
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "/slots probe failed for instance {Id}", instance.Id);
        }

        server.LastHealthCheck = DateTime.UtcNow;
        server.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
    }

    private static double CalculateCpuPercent(Docker.DotNet.Models.ContainerStatsResponse stats)
    {
        // Docker stats delta calculation matches the CLI's rendering.
        var cpuDelta = (double)(stats.CPUStats?.CPUUsage?.TotalUsage ?? 0)
            - (stats.PreCPUStats?.CPUUsage?.TotalUsage ?? 0);
        var systemDelta = (double)(stats.CPUStats?.SystemUsage ?? 0)
            - (stats.PreCPUStats?.SystemUsage ?? 0);
        var cores = stats.CPUStats?.OnlineCPUs ?? (uint)(stats.CPUStats?.CPUUsage?.PercpuUsage?.Count ?? 1);
        if (systemDelta <= 0 || cpuDelta < 0 || cores == 0) return 0;
        return Math.Round(cpuDelta / systemDelta * cores * 100.0, 2);
    }
}
