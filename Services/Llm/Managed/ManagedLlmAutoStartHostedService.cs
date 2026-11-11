using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using static Program;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// On application boot, brings the managed LLM runtime online without requiring
/// manual admin clicks:
///
/// 1. Waits briefly for migrations/seeders to finish.
/// 2. Checks whether Docker is reachable. If not, exits silently — the feature
///    is best-effort and the app still works via BYO servers + cloud providers.
/// 3. For each seeded <see cref="LlmModelFile"/> in <c>NotStarted</c> state,
///    queues a download (so the Qwen + Nomic GGUFs arrive on disk without
///    the admin needing to click anything in the UI).
/// 4. For each <see cref="ManagedLlmInstance"/> in <c>Stopped</c> state whose
///    model file is already <c>Complete</c> on disk, starts the container.
///
/// This is the bridge between "SailNexus shipped to a customer" and "customer
/// has a working local LLM stack" — no manual setup required.
/// </summary>
public class ManagedLlmAutoStartHostedService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerSetup _dockerSetup;
    private readonly IManagedLlmLifecycle _lifecycle;
    private readonly IModelFileDownloader _downloader;
    private readonly IModelFileMaintenance _maintenance;
    private readonly IManagedLlmReadinessGate _readinessGate;
    private readonly IBootGate _bootGate;
    private readonly IMigrationReadySignal _migrationReadySignal;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger<ManagedLlmAutoStartHostedService> _logger;

    public ManagedLlmAutoStartHostedService(
        IServiceScopeFactory scopeFactory,
        IDockerSetup dockerSetup,
        IManagedLlmLifecycle lifecycle,
        IModelFileDownloader downloader,
        IModelFileMaintenance maintenance,
        IManagedLlmReadinessGate readinessGate,
        IBootGate bootGate,
        IMigrationReadySignal migrationReadySignal,
        IOptions<ManagedLlmOptions> options,
        ILogger<ManagedLlmAutoStartHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _dockerSetup = dockerSetup;
        _lifecycle = lifecycle;
        _downloader = downloader;
        _maintenance = maintenance;
        _readinessGate = readinessGate;
        _bootGate = bootGate;
        _migrationReadySignal = migrationReadySignal;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Wait for database migrations to complete before querying tables
        try
        {
            await _migrationReadySignal.WaitAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        if (!_options.Enabled)
        {
            _logger.LogInformation("Managed LLM auto-start disabled via config — skipping");
            _readinessGate.SignalFirstPassCompleted();
            return;
        }

        // Wait for the reconciler's startup adoption pass so we never call
        // StartAsync on an instance whose container is already running (or
        // whose name is still held by a stale orphan). Bounded — if adoption
        // hangs past 30s we proceed anyway and rely on DockerRuntime's
        // idempotent CreateContainerAsync to avoid name collisions.
        try
        {
            await _bootGate.WaitForSignalAsync(BootSignals.ManagedLlmAdoption, stoppingToken)
                .WaitAsync(TimeSpan.FromSeconds(30), stoppingToken);
        }
        catch (TimeoutException)
        {
            _logger.LogWarning(
                "Reconciler adoption did not complete in 30s — proceeding; idempotent CreateContainerAsync handles collisions");
        }
        catch (OperationCanceledException) { return; }

        // Short breather after adoption before the first poll.
        try { await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken); }
        catch (OperationCanceledException) { return; }

        // Reconcile stuck Downloading/Queued model files before the first
        // auto-start pass. When dotnet-watch or a host reboot killed a
        // SHA-verify mid-flight, the row stays Downloading forever while
        // the bytes are already complete on disk. This catches that case
        // so dependent instances (e.g. qwen-text waiting on mmproj) can
        // actually start instead of parking for hours.
        try
        {
            await _maintenance.ReconcileDownloadingStateAsync(stoppingToken);
        }
        catch (OperationCanceledException) { return; }
        catch (Exception exc)
        {
            _logger.LogWarning(exc,
                "Model-file startup reconcile failed (non-fatal) — downloads will still be retried on their own schedule");
        }

        // One-shot preflight: if the operator configured any CUDA-variant
        // managed instance but the Docker daemon has no nvidia runtime
        // registered, log a LOUD warning pointing at the fix. Don't block
        // boot — CPU instances and BYO servers keep working.
        try
        {
            if (await _dockerSetup.IsAvailableAsync(stoppingToken))
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
                var hasCuda = await db.ManagedLlmInstances
                    .AnyAsync(i => i.Variant == LlmRuntimeVariant.Cuda, stoppingToken);
                if (hasCuda && !await _dockerSetup.HasNvidiaRuntimeAsync(stoppingToken))
                {
                    _logger.LogWarning(
                        "Managed CUDA instance(s) configured but host Docker daemon has no " +
                        "'nvidia' runtime registered. GPU passthrough will fail. Install " +
                        "nvidia-container-toolkit on the host and restart dockerd: " +
                        "`sudo apt install nvidia-container-toolkit && sudo systemctl restart docker`. " +
                        "Until then, switch instances to CPU variant or disable them.");
                }
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "NVIDIA runtime preflight check failed (non-fatal)");
        }

        var announcedUnavailable = false;
        var downloadKicked = false;
        var firstPassSignaled = false;

        // Persistent loop: on every pass, (re)check Docker, kick off any
        // NotStarted seeded downloads exactly once, then auto-start any instance
        // whose model just finished downloading. Large GGUF downloads take
        // minutes; we can't assume they're done on the first pass.
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (!await _dockerSetup.IsAvailableAsync(stoppingToken))
                {
                    if (!announcedUnavailable)
                    {
                        _logger.LogInformation(
                            "Docker unreachable — managed LLM auto-start skipped. " +
                            "BYO servers and cloud providers keep working. Fix the " +
                            "socket mount (see docs/MANAGED_LLM_SETUP.md) to enable.");
                        announcedUnavailable = true;
                    }
                }
                else
                {
                    announcedUnavailable = false;

                    if (!downloadKicked)
                    {
                        await AutoDownloadSeededModelsAsync(stoppingToken);
                        downloadKicked = true;
                    }

                    var started = await AutoStartReadyInstancesAsync(stoppingToken);
                    if (started > 0)
                    {
                        _logger.LogInformation("Auto-started {Count} managed instance(s)", started);
                    }

                    // Once every instance is running (or failed and admin will look),
                    // we can back off to a much slower cadence — but keep looping so
                    // a manually-stopped-then-re-enabled instance eventually restarts.
                }
            }
            catch (Exception exc)
            {
                _logger.LogError(exc, "Managed LLM auto-start cycle failed");
            }

            // Release the readiness gate after the first full pass so downstream
            // services (LlmStartupService, LlmServerRegistrationService) stop waiting.
            // Signaling inside the loop rather than once-up-front means downstream
            // services wait until at least one real pass has tried to bring
            // instances online — not just until this hosted service was
            // constructed.
            if (!firstPassSignaled)
            {
                _readinessGate.SignalFirstPassCompleted();
                firstPassSignaled = true;
            }

            try { await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task AutoDownloadSeededModelsAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var pending = await db.LlmModelFiles
            .Where(f => f.CatalogSlug != null
                     && f.Status == ModelDownloadStatus.NotStarted)
            .Select(f => f.CatalogSlug!)
            .ToListAsync(ct);

        foreach (var slug in pending)
        {
            try
            {
                _logger.LogInformation("Auto-downloading seeded model '{Slug}'", slug);
                await _downloader.DownloadFromCatalogAsync(slug, ct);
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "Auto-download failed for '{Slug}' — admin can retry via Models tab", slug);
            }
        }
    }

    private async Task<int> AutoStartReadyInstancesAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        // Load all instances with their dependencies in one trip — we can't
        // filter companion-file status server-side without N+1 because EF
        // query translation on nullable nav chains is gnarly. 2-3 rows max
        // so materializing is fine.
        var instances = await db.ManagedLlmInstances
            .Include(i => i.LlmModelFile)
            .Include(i => i.MmprojModelFile)
            .Include(i => i.LlmServer)
            .ToListAsync(ct);

        var startedCount = 0;

        foreach (var instance in instances)
        {
            // Respect operator intent: if the admin has explicitly disabled
            // the server, do NOT auto-start on boot. Re-enabling via UI
            // triggers a deliberate start through ConfigurationManager.
            if (instance.LlmServer is { OperatorEnabled: false })
            {
                _logger.LogDebug(
                    "Skipping auto-start for instance {Id} ({Name}) — operator-disabled",
                    instance.Id, instance.Name);
                continue;
            }

            // Primary model file must be downloaded.
            if (instance.LlmModelFile.Status != ModelDownloadStatus.Complete) continue;

            // When the instance declares Vision and has a companion mmproj FK,
            // that file MUST be Complete too — otherwise we'd start text-only
            // and silently fail vision requests. Wait for it.
            var needsMmproj = (instance.Capabilities & LlmModelType.Vision) != 0
                              && instance.MmprojModelFileId.HasValue;
            if (needsMmproj && instance.MmprojModelFile?.Status != ModelDownloadStatus.Complete)
            {
                continue;
            }

            // Stopped OR previously-Failed → (re)start on boot. Failed is
            // included so a transient failure on a prior session (missing
            // model file at the time, GPU contention, daemon restart mid-
            // start) doesn't require manual admin intervention. Operator
            // opt-out is still honored via OperatorEnabled above; Crashed
            // is handled separately by the reconciler's bounded-backoff
            // auto-recovery path.
            if (instance.Status == ManagedInstanceStatus.Stopped
                || instance.Status == ManagedInstanceStatus.Failed)
            {
                try
                {
                    _logger.LogInformation(
                        "Auto-starting managed instance {Id} ({Name}) — prior status={Status}",
                        instance.Id, instance.Name, instance.Status);
                    // Reset Failed → Stopped before StartAsync so the
                    // orchestrator's own Starting-state transition doesn't
                    // collide with a stale Failed.
                    if (instance.Status == ManagedInstanceStatus.Failed)
                    {
                        instance.Status = ManagedInstanceStatus.Stopped;
                        instance.LastError = null;
                        instance.UpdatedAt = DateTime.UtcNow;
                        await db.SaveChangesAsync(ct);
                    }
                    await _lifecycle.StartAsync(instance.Id, ct);
                    startedCount++;
                }
                catch (Exception exc)
                {
                    _logger.LogWarning(exc,
                        "Auto-start failed for instance {Id} — admin can retry via Runtime tab",
                        instance.Id);
                }
                continue;
            }

            // Running but started text-only before the mmproj finished
            // downloading: restart once so it picks up --mmproj. We mark the
            // upgrade with an in-memory set so we don't restart in a loop.
            if (instance.Status == ManagedInstanceStatus.Running
                && needsMmproj
                && _mmprojUpgradedIds.Add(instance.Id)
                && instance.LastStartedAt.HasValue
                && instance.MmprojModelFile?.UpdatedAt > instance.LastStartedAt)
            {
                try
                {
                    _logger.LogInformation(
                        "Restarting instance {Id} to pick up newly-downloaded mmproj companion",
                        instance.Id);
                    await _lifecycle.RestartAsync(instance.Id, ct);
                }
                catch (Exception exc)
                {
                    _logger.LogWarning(exc,
                        "mmproj-upgrade restart failed for instance {Id}",
                        instance.Id);
                }
            }
        }

        return startedCount;
    }

    // Tracks which instances we've already upgraded with a mmproj-restart,
    // so the 20s polling loop doesn't keep restarting them.
    private readonly HashSet<int> _mmprojUpgradedIds = new();
}
