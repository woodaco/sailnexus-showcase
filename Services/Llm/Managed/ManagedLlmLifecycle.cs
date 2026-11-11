using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <inheritdoc />
public sealed class ManagedLlmLifecycle : IManagedLlmLifecycle
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerRuntimeFactory _runtimeFactory;
    private readonly IGpuScheduler? _gpuScheduler;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly IManagedLlmHealthProbe _healthProbe;
    private readonly ManagedLlmOptions _options;
    private readonly ManagedLlmOrchestratorShared _shared;
    private readonly ILogger<ManagedLlmLifecycle> _logger;

    public ManagedLlmLifecycle(
        IServiceScopeFactory scopeFactory,
        IDockerRuntimeFactory runtimeFactory,
        IManagedLlmBroadcaster broadcaster,
        IManagedLlmHealthProbe healthProbe,
        IOptions<ManagedLlmOptions> options,
        ILogger<ManagedLlmLifecycle> logger,
        IGpuScheduler? gpuScheduler = null)
    {
        _scopeFactory = scopeFactory;
        _runtimeFactory = runtimeFactory;
        _gpuScheduler = gpuScheduler;
        _broadcaster = broadcaster;
        _healthProbe = healthProbe;
        _options = options.Value;
        _logger = logger;
        _shared = new ManagedLlmOrchestratorShared(scopeFactory, runtimeFactory, logger);
    }

    public async Task StartAsync(int id, CancellationToken ct = default)
    {
        if (!_options.Enabled)
        {
            // The Docker client itself is always available (the system
            // containers page uses it); spawning managed instances is what
            // the flag switches off.
            throw new InvalidOperationException(
                "Managed LLM orchestration is disabled (ManagedLlm:Enabled=false) — instances cannot be started.");
        }

        var gate = ManagedLlmLocks.GetLock(id);
        await gate.WaitAsync(ct);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var instance = await db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .Include(i => i.MmprojModelFile)
                .FirstOrDefaultAsync(i => i.Id == id, ct)
                ?? throw new InvalidOperationException($"Instance {id} not found");

            if (instance.Status == ManagedInstanceStatus.Running || instance.Status == ManagedInstanceStatus.Starting)
            {
                _logger.LogInformation("Instance {Id} already {Status} — skipping start", id, instance.Status);
                return;
            }

            await _shared.WriteAuditAsync(scope.ServiceProvider,
                action: "ManagedLlm.Spawn",
                instanceId: instance.Id,
                instanceName: instance.Name,
                modelName: instance.LlmModelFile?.FileName,
                extraDetails: $"variant={instance.Variant} port={instance.HostPort}");

            // Remote-engine presence check: the model file has to be on the
            // target engine's volume before we can start a container against
            // it. Default engine shares the backend's local volume, so the
            // check is a no-op there. Mmproj companion file same rule.
            if (instance.EngineId.HasValue)
            {
                var missing = await ManagedLlmOrchestratorShared.FindMissingModelsOnEngineAsync(
                    db, instance, instance.EngineId.Value, ct);
                if (missing.Count > 0)
                {
                    var msg = $"Model file(s) not yet synced to engine: {string.Join(", ", missing)}. " +
                              "Click 'Sync to engine' on each file in the Models tab.";
                    instance.Status = ManagedInstanceStatus.Failed;
                    instance.LastError = msg;
                    instance.UpdatedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                    await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);
                    throw new InvalidOperationException(msg);
                }
            }

            instance.Status = ManagedInstanceStatus.Starting;
            instance.LastError = null;
            instance.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);

            // Stack-scoped name: every stack's DB numbers instances from 1, so
            // without the stack id two stacks would share (and force-remove)
            // each other's "sailnexus-llama-1-qwen-text".
            var containerName = ManagedLlmHelpers.BuildContainerName(_options, instance.Id, instance.Name);

            // Resolve runtime based on the instance's EngineId. Null / default
            // engine keeps the existing singleton path; remote engines get a
            // TLS client constructed from their DB row.
            var setup = await _runtimeFactory.GetSetupAsync(instance.EngineId, ct);
            var lifecycle = await _runtimeFactory.GetContainerLifecycleAsync(instance.EngineId, ct);

            try
            {
                await setup.EnsureNetworkAsync(_options.LlmNetworkName, ct);
                await setup.EnsureVolumeAsync(_options.ModelsVolumeName, ct);

                var image = instance.Variant == LlmRuntimeVariant.Cuda ? _options.CudaImage : _options.CpuImage;

                try { await setup.PullImageAsync(image, progress: null, ct); }
                catch (Exception exc) { _logger.LogWarning(exc, "Image pull for {Image} failed (may already be local)", image); }

                if (!string.IsNullOrEmpty(instance.ContainerId))
                {
                    try { await lifecycle.RemoveAsync(instance.ContainerId!, force: true, ct); }
                    catch (Exception exc) { _logger.LogDebug(exc, "Stale container cleanup for {Id} failed", id); }
                    instance.ContainerId = null;
                }

                // When ModelsPathOnBackend points at a host path (bind mount
                // inside the backend container), propagate it to the spawned
                // llama-server container as a bind mount too — both backend
                // and child containers then see the same filesystem. When
                // it's unset or points at the in-container volume mount
                // (/var/lib/sailnexus/llm-models), DockerRuntime falls back
                // to the shared named volume.
                string? modelsHostPath = null;
                if (!string.IsNullOrWhiteSpace(_options.ModelsHostPath))
                {
                    modelsHostPath = Path.GetFullPath(_options.ModelsHostPath);
                }

                // GPU allocation: reserves capacity in ManagedGpuAllocations
                // before we spawn the container. Throws InvalidOperationException
                // with a concrete "need X MB, have Y MB free" message when the
                // scheduler can't satisfy the request. Caller's catch flips
                // Status=Failed and surfaces the error on the UI.
                GpuAllocationResult? gpuAlloc = null;
                if (_gpuScheduler is not null && instance.Variant == LlmRuntimeVariant.Cuda)
                {
                    gpuAlloc = await _gpuScheduler.AllocateAsync(instance.Id, ct);
                }

                // Load the linked LlmServer's ApiKey so BuildLlamaServerArgs
                // can emit --api-key. Cannot happen earlier because the
                // Starting-status save above invalidates the prior server
                // reference; re-loading here gets the decrypted plaintext
                // via the FieldEncryption converter.
                var preStartServer = await db.LlmServers
                    .FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
                var apiKey = preStartServer?.ApiKey;

                var spec = new ContainerSpec
                {
                    Name = containerName,
                    Image = image,
                    Args = ManagedLlmLaunchArgs.Build(instance, apiKey, _logger),
                    NetworkName = _options.LlmNetworkName,
                    ModelsVolumeName = _options.ModelsVolumeName,
                    ModelsHostPath = modelsHostPath,
                    // Not published unless ManagedLlm:PublishHostPort (then a
                    // Docker-assigned ephemeral port). instance.HostPort is a
                    // per-database id, not a host port — publishing it would
                    // collide with every other stack's instance #1.
                    HostPort = _options.PublishHostPort ? 0 : null,
                    // Per-instance overrides win; otherwise fall back to the
                    // ManagedLlm:Defaults section so a misconfigured GGUF
                    // can never OOM the host. 0 on both still means
                    // "unlimited" — only reachable when the operator has
                    // explicitly zeroed the appsettings defaults too.
                    MemoryLimitBytes = instance.MemoryLimitBytes > 0
                        ? instance.MemoryLimitBytes
                        : (_options.Defaults.MemoryLimitMb > 0
                            ? _options.Defaults.MemoryLimitMb * 1024L * 1024L
                            : 0L),
                    CpuLimit = instance.CpuLimit > 0
                        ? instance.CpuLimit
                        : _options.Defaults.CpuLimit,
                    RequestGpu = instance.Variant == LlmRuntimeVariant.Cuda,
                    GpuIndex = instance.MainGpuIndex,
                    GpuRefs = gpuAlloc is { GpuRefs.Count: > 0 } ? gpuAlloc.GpuRefs : null,
                    Labels = new Dictionary<string, string>
                    {
                        [DockerEngineClient.ManagedLabel] = "true",
                        [DockerEngineClient.InstanceIdLabel] = instance.Id.ToString(),
                        // Ownership: the reconciler only adopts / prunes
                        // containers whose stack label matches its own.
                        [DockerEngineClient.StackLabel] = _options.EffectiveStackId,
                        [ManagedLlmHelpers.ConfigFingerprintLabel] = ManagedLlmHelpers.ComputeConfigFingerprint(instance),
                        // Compose project labels so `docker compose -p <project> ps`
                        // lists our spawned containers alongside the rest of the
                        // stack. Without these, spawned containers exist in
                        // `docker ps` but are invisible to `docker compose`
                        // commands, which is confusing for operators. The
                        // project label is configurable via ManagedLlm:ComposeProjectLabel
                        // so the e2e stack can group spawned instances under
                        // `sailnexus-e2e` instead of the dev `sailnexus`.
                        ["com.docker.compose.project"] = _options.ComposeProjectLabel,
                        ["com.docker.compose.service"] = $"managed-llm-{ManagedLlmHelpers.SanitizeName(instance.Name)}",
                        // Watchtower: scope with the rest of sailnexus, but DO NOT
                        // auto-update — spawned containers are pinned to the image
                        // tag stored on the instance, the admin controls rollout.
                        ["com.centurylinklabs.watchtower.scope"] = "sailnexus",
                        ["com.centurylinklabs.watchtower.enable"] = "false",
                    }
                };

                var containerId = await lifecycle.CreateContainerAsync(spec, ct);
                instance.ContainerId = containerId;

                // Routing URL stored on LlmServer is the container-DNS form.
                // Both the .NET backend and the Python router resolve it via
                // the sailnexus-llm network they share with this container.
                var reachableUrl = ManagedLlmHelpers.BuildRoutingUrl(containerName);
                var server = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
                if (server is not null)
                {
                    if (server.Url != reachableUrl) server.Url = reachableUrl;
                    // Do NOT flip IsEnabled=true yet — we wait until readiness check passes.
                    server.UpdatedAt = DateTime.UtcNow;
                }
                await db.SaveChangesAsync(ct);

                await lifecycle.StartAsync(containerId, ct);
                if (_options.PublishHostPort)
                {
                    await LogPublishedPortAsync(instance.EngineId, containerId, containerName, ct);
                }

                var healthy = await WaitForReadyAsync(containerName, instance.HostPort, apiKey, TimeSpan.FromSeconds(90), ct);

                // Re-read the instance — the reconciler may have updated it during our wait.
                var fresh = await db.ManagedLlmInstances.FirstOrDefaultAsync(i => i.Id == id, ct);
                if (fresh is null) return;

                var freshServer = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == fresh.LlmServerId, ct);

                if (healthy)
                {
                    fresh.Status = ManagedInstanceStatus.Running;
                    fresh.LastStartedAt = DateTime.UtcNow;
                    fresh.LastError = null;
                    // Only now does the router start routing to this server.
                    if (freshServer is not null)
                    {
                        if (!freshServer.IsEnabled)
                        {
                            freshServer.IsEnabled = true;
                            freshServer.HealthStatus = LlmServerHealthStatus.Healthy;
                        }
                        // Managed-only shortcut: we passed --ctx-size at spawn,
                        // so we are the authoritative source of this value.
                        freshServer.DetectedContextWindow = fresh.ContextSize;
                        freshServer.ContextWindowSource = "managed_launch_args";
                        freshServer.UpdatedAt = DateTime.UtcNow;
                    }
                }
                else if (fresh.Status == ManagedInstanceStatus.Starting)
                {
                    fresh.Status = ManagedInstanceStatus.Failed;
                    fresh.LastError = "Instance failed readiness check within 90 seconds.";
                    if (freshServer is not null)
                    {
                        freshServer.IsEnabled = false;
                        freshServer.HealthStatus = LlmServerHealthStatus.Offline;
                        freshServer.UpdatedAt = DateTime.UtcNow;
                    }
                }
                fresh.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                await _broadcaster.InstanceStatusChangedAsync(fresh, ct: ct);

                // Tell Python to reload now — cuts the 60s poll lag to ~2-4s.
                // Only fire when the server is actually enabled for routing.
                if (freshServer is { IsEnabled: true })
                {
                    _shared.FirePythonReloadWebhook($"instance {id} started");
                    // Re-run model-type route auto-config so the just-spawned
                    // instance is picked up for text/embedding/vision routes
                    // without requiring the admin to click Auto-Configure.
                    _shared.FireAutoConfigureInBackground($"instance {id} became healthy");
                }
            }
            catch (Exception exc)
            {
                _logger.LogError(exc, "Failed to start managed instance {Id}", id);
                instance.Status = ManagedInstanceStatus.Failed;
                instance.LastError = exc.Message;
                instance.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(CancellationToken.None);
                await _broadcaster.InstanceStatusChangedAsync(instance, exc.Message, CancellationToken.None);
                throw;
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task StopAsync(int id, CancellationToken ct = default)
    {
        var gate = ManagedLlmLocks.GetLock(id);
        await gate.WaitAsync(ct);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var instance = await db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .FirstOrDefaultAsync(i => i.Id == id, ct)
                ?? throw new InvalidOperationException($"Instance {id} not found");

            await _shared.WriteAuditAsync(scope.ServiceProvider,
                action: "ManagedLlm.Stop",
                instanceId: instance.Id,
                instanceName: instance.Name,
                modelName: instance.LlmModelFile?.FileName,
                extraDetails: $"containerId={(string.IsNullOrEmpty(instance.ContainerId) ? "-" : instance.ContainerId)}");

            if (string.IsNullOrEmpty(instance.ContainerId))
            {
                instance.Status = ManagedInstanceStatus.Stopped;
                instance.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);
                return;
            }

            instance.Status = ManagedInstanceStatus.Stopping;
            instance.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);

            var lifecycle = await _runtimeFactory.GetContainerLifecycleAsync(instance.EngineId, ct);

            try
            {
                await lifecycle.StopAsync(instance.ContainerId!, timeoutSeconds: 15, ct);
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "Stop for {Id} encountered error (best-effort)", id);
            }

            try
            {
                await lifecycle.RemoveAsync(instance.ContainerId!, force: false, ct);
            }
            catch (Docker.DotNet.DockerContainerNotFoundException)
            {
                // Already gone — fine.
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "Remove for {Id} encountered error (best-effort)", id);
            }

            // Release the GPU allocation — instance no longer occupies any
            // reserved VRAM even though the row may be promptly re-created
            // if the operator re-enables it.
            if (_gpuScheduler is not null)
            {
                try { await _gpuScheduler.FreeAsync(id, ct); }
                catch (Exception exc) { _logger.LogDebug(exc, "GPU-scheduler free for {Id} failed", id); }
            }

            instance.ContainerId = null;
            instance.Status = ManagedInstanceStatus.Stopped;
            instance.LastStoppedAt = DateTime.UtcNow;
            instance.UpdatedAt = DateTime.UtcNow;

            // Flip the auto-created server row off so the router stops targeting it.
            var stoppedServer = await db.LlmServers.FirstOrDefaultAsync(s => s.Id == instance.LlmServerId, ct);
            var serverWasEnabled = stoppedServer is { IsEnabled: true };
            if (stoppedServer is not null && stoppedServer.IsEnabled)
            {
                stoppedServer.IsEnabled = false;
                stoppedServer.HealthStatus = LlmServerHealthStatus.Offline;
                stoppedServer.UpdatedAt = DateTime.UtcNow;
            }

            await db.SaveChangesAsync(ct);
            await _broadcaster.InstanceStatusChangedAsync(instance, ct: ct);

            // Tell Python to drop this server from routing rotation immediately.
            if (serverWasEnabled)
            {
                _shared.FirePythonReloadWebhook($"instance {id} stopped");
            }
        }
        finally
        {
            gate.Release();
        }
    }

    public async Task RestartAsync(int id, CancellationToken ct = default)
    {
        await StopAsync(id, ct);
        await StartAsync(id, ct);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var instance = await db.ManagedLlmInstances
            .Include(i => i.LlmModelFile)
            .FirstOrDefaultAsync(i => i.Id == id, ct);
        if (instance is not null)
        {
            instance.RestartCount++;
            instance.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);

            await _shared.WriteAuditAsync(scope.ServiceProvider,
                action: "ManagedLlm.Restart",
                instanceId: instance.Id,
                instanceName: instance.Name,
                modelName: instance.LlmModelFile?.FileName,
                extraDetails: $"restartCount={instance.RestartCount}");
        }
    }

    public async Task DeleteAsync(int id, CancellationToken ct = default)
    {
        var gate = ManagedLlmLocks.GetLock(id);
        await gate.WaitAsync(ct);
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var instance = await db.ManagedLlmInstances
                .Include(i => i.LlmModelFile)
                .FirstOrDefaultAsync(i => i.Id == id, ct);
            if (instance is null) return;

            await _shared.WriteAuditAsync(scope.ServiceProvider,
                action: "ManagedLlm.Delete",
                instanceId: instance.Id,
                instanceName: instance.Name,
                modelName: instance.LlmModelFile?.FileName,
                extraDetails: $"containerId={(string.IsNullOrEmpty(instance.ContainerId) ? "-" : instance.ContainerId)}");

            if (!string.IsNullOrEmpty(instance.ContainerId))
            {
                var lifecycle = await _runtimeFactory.GetContainerLifecycleAsync(instance.EngineId, ct);
                try { await lifecycle.RemoveAsync(instance.ContainerId!, force: true, ct); }
                catch (Docker.DotNet.DockerContainerNotFoundException) { /* already gone */ }
                catch (Exception exc) { _logger.LogDebug(exc, "Remove container for {Id} failed (already gone?)", id); }
            }

            if (_gpuScheduler is not null)
            {
                try { await _gpuScheduler.FreeAsync(id, ct); }
                catch (Exception exc) { _logger.LogDebug(exc, "GPU-scheduler free for {Id} failed on delete", id); }
            }

            // FK cascade from ManagedLlmInstance → LlmServer removes the auto-created
            // server row, and LlmServerMap's HasMany(ModelConfigs).OnDelete(Cascade)
            // in turn drops any LlmServerModelConfig rows that pointed at it.
            db.ManagedLlmInstances.Remove(instance);
            await db.SaveChangesAsync(ct);

            await _broadcaster.InstanceDeletedAsync(id, ct);
        }
        finally
        {
            gate.Release();
            // Clean up the lock entry to avoid unbounded growth.
            if (ManagedLlmLocks.InstanceLocks.TryRemove(id, out var removed)) removed.Dispose();
        }
    }

    /// <summary>
    /// Log the Docker-assigned ephemeral host port an opted-in
    /// (<c>ManagedLlm:PublishHostPort</c>) instance landed on, so an operator
    /// knows where to point curl. Best-effort: never fails the start.
    /// </summary>
    private async Task LogPublishedPortAsync(int? engineId, string containerId, string containerName, CancellationToken ct)
    {
        try
        {
            var inventory = await _runtimeFactory.GetContainerInventoryAsync(engineId, ct);
            var inspect = await inventory.InspectAsync(containerId, ct);
            if (inspect?.NetworkSettings?.Ports is { } ports
                && ports.TryGetValue("8080/tcp", out var bindings)
                && bindings is { Count: > 0 })
            {
                _logger.LogInformation(
                    "Managed container {Container} published on {HostIp}:{HostPort} (ephemeral, operator debugging only)",
                    containerName, bindings[0].HostIP, bindings[0].HostPort);
            }
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "Could not read published port for {Container}", containerName);
        }
    }

    private async Task<bool> WaitForReadyAsync(
        string containerName, int hostPort, string? apiKey, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            if (await _healthProbe.ProbeReadyOnceAsync(containerName, hostPort, apiKey, TimeSpan.FromSeconds(3), ct))
            {
                return true;
            }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
        return false;
    }
}

/// <summary>
/// llama-server CLI argument assembly. Extracted from the Lifecycle slice
/// so a dedicated unit-test surface can target it without booting the
/// entire spawn path.
/// </summary>
internal static class ManagedLlmLaunchArgs
{
    public static string[] Build(ManagedLlmInstance instance, string? apiKey, ILogger logger)
    {
        var modelFileName = Path.GetFileName(instance.LlmModelFile.FileName);
        // --host 0.0.0.0 inside the container because the sailnexus-llm
        // bridge network reaches the service by container name when
        // backend runs in Docker, and the host-side port binding is
        // locked to 127.0.0.1 by DockerRuntime. The API key below is the
        // real authentication boundary — no one on the LAN can hit /v1/*
        // without the Bearer token.
        var args = new List<string>
        {
            "--model", $"/models/{modelFileName}",
            "--port", "8080",
            "--host", "0.0.0.0",
            "--ctx-size", instance.ContextSize.ToString(),
            "--parallel", instance.Parallel.ToString(),
            "--n-gpu-layers", instance.GpuLayers.ToString()
        };

        // Require an API key for every managed spawn. Missing key is a
        // code bug — fail loud rather than silently ship an unauth server.
        if (string.IsNullOrEmpty(apiKey))
        {
            throw new InvalidOperationException(
                $"Instance {instance.Id} ({instance.Name}) has no ApiKey on its LlmServer row. " +
                "Managed llama-server containers are never spawned without authentication.");
        }
        args.Add("--api-key");
        args.Add(apiKey);

        if (instance.EmbeddingMode) args.Add("--embedding");
        if (instance.RerankerMode) args.Add("--reranking");
        if (instance.MainGpuIndex.HasValue)
        {
            args.Add("--main-gpu");
            args.Add(instance.MainGpuIndex.Value.ToString());
        }

        // Vision projector: use the explicit FK (MmprojModelFile) to locate
        // the companion file. Only include --mmproj when the file is actually
        // Complete on disk; otherwise start text-only and the auto-starter
        // will restart us once the projector finishes downloading.
        if ((instance.Capabilities & LlmModelType.Vision) != 0
            && instance.MmprojModelFile is { Status: ModelDownloadStatus.Complete } mmproj
            && File.Exists(mmproj.LocalPath))
        {
            args.Add("--mmproj");
            args.Add($"/models/{Path.GetFileName(mmproj.FileName)}");
        }
        else if ((instance.Capabilities & LlmModelType.Vision) != 0)
        {
            logger.LogInformation(
                "Instance {Id} declares Vision but mmproj companion is not ready " +
                "(FK={MmprojId}, status={Status}). Starting text-only; vision " +
                "will come online after the projector downloads + instance restarts.",
                instance.Id,
                instance.MmprojModelFileId,
                instance.MmprojModelFile?.Status.ToString() ?? "missing");
        }

        // KV cache quantization — saves 50-75% VRAM on long contexts.
        if (instance.CacheTypeK != KvCacheType.F16)
        {
            args.Add("--cache-type-k");
            args.Add(ManagedLlmHelpers.CacheTypeArg(instance.CacheTypeK));
        }
        if (instance.CacheTypeV != KvCacheType.F16)
        {
            args.Add("--cache-type-v");
            args.Add(ManagedLlmHelpers.CacheTypeArg(instance.CacheTypeV));
        }

        if (instance.FlashAttention) args.Add("--flash-attn");
        if (instance.Threads > 0) { args.Add("-t"); args.Add(instance.Threads.ToString()); }
        if (instance.ThreadsBatch > 0) { args.Add("-tb"); args.Add(instance.ThreadsBatch.ToString()); }

        // Embedding models must pool every token of a single input in one
        // forward pass. If the operator didn't specify batch/ubatch on an
        // embedding instance, default them to the full context size so that
        // a single input up to ctx-size tokens is guaranteed to fit.
        var effectiveBatch = instance.BatchSize > 0
            ? instance.BatchSize
            : (instance.EmbeddingMode ? instance.ContextSize : 0);
        var effectiveUBatch = instance.UBatchSize > 0
            ? instance.UBatchSize
            : (instance.EmbeddingMode ? instance.ContextSize : 0);
        if (effectiveBatch > 0) { args.Add("-b"); args.Add(effectiveBatch.ToString()); }
        if (effectiveUBatch > 0) { args.Add("-ub"); args.Add(effectiveUBatch.ToString()); }

        if (!string.IsNullOrWhiteSpace(instance.TensorSplit))
        {
            args.Add("--tensor-split");
            args.Add(instance.TensorSplit.Trim());
        }

        if (instance.UseMlock) args.Add("--mlock");
        if (instance.NoMmap) args.Add("--no-mmap");

        if (!string.IsNullOrWhiteSpace(instance.AdditionalArgs))
        {
            // AdditionalArgs is admin-controlled free text. Validate it
            // against the whitelist at spawn time — defense-in-depth
            // alongside the Create/Update-time validation, so even a row
            // written directly to the DB can't smuggle --api-key, --lora,
            // --model, or other dangerous flags through.
            ManagedLlmHelpers.ValidateAdditionalArgs(instance.AdditionalArgs);
            args.AddRange(instance.AdditionalArgs.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        }

        return args.ToArray();
    }
}
