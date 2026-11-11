using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using SailNexus.Services;
using SailNexus.Services.Integration;
using SailNexus.Services.Llm.Managed;

namespace SailNexus.Services.Testing;

/// <summary>
/// Boot-time bootstrap that materializes the managed-LLM topology when
/// the E2E backend container starts. Without this, every scenario hits
/// 503 from <c>PythonLlmClientHttp.IsLlmServiceReadyAsync</c> because the
/// E2E truncate wipes <c>ManagedLlmInstances</c> / <c>LlmServers</c>
/// rows and <c>ManagedLlmAutoStartHostedService</c>'s 20-second cadence
/// can't beat the first scenario's recommendation call.
///
/// We pre-seed two managed instances using the GGUFs already present
/// on disk in <c>./dev-data/models</c>:
///   * <c>e2e-text</c> — Qwen3.5-9B Q4_K_M, text generation
///   * <c>e2e-embed</c> — nomic-embed-text v1.5 Q8_0, embeddings
///
/// Both are spawned synchronously at startup via
/// <see cref="IManagedLlmLifecycle.StartAsync"/>, which blocks on a
/// 90-second readiness check. <c>compose up --wait</c> doesn't return
/// until the backend healthcheck passes, so by the time the test
/// harness fires its first request the LLM stack is fully ready.
///
/// Idempotent: subsequent boots see the instances exist and exit
/// immediately. The reset path in <see cref="E2ETestDataSeeder"/>
/// excludes the LLM infra tables from <c>TruncateAllDataAsync</c> so
/// these rows survive scenario-level resets.
/// </summary>
public sealed class E2ELlmBootstrapHostedService : BackgroundService
{
    private readonly IServiceProvider _services;
    private readonly ILogger<E2ELlmBootstrapHostedService> _logger;

    public E2ELlmBootstrapHostedService(
        IServiceProvider services,
        ILogger<E2ELlmBootstrapHostedService> logger)
    {
        _services = services;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Wait for EF migrations to finish so LlmModelFiles /
            // ManagedLlmInstances tables exist.
            var migrationSignal = _services.GetRequiredService<Program.IMigrationReadySignal>();
            await migrationSignal.WaitAsync(stoppingToken);

            await using var scope = _services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var instanceManager = scope.ServiceProvider.GetRequiredService<IManagedLlmInstanceManager>();
            var lifecycle = scope.ServiceProvider.GetRequiredService<IManagedLlmLifecycle>();
            var managedLlmOptions = scope.ServiceProvider.GetRequiredService<IOptions<ManagedLlmOptions>>().Value;
            var bootGate = scope.ServiceProvider.GetRequiredService<IBootGate>();

            // Wait for the reconciler's adoption pass to settle. On a
            // restart with a preserved sqlserver volume, instances may
            // have Status=Running in the DB but no actual container
            // (e.g. operator removed the containers between runs). The
            // adoption pass detects that mismatch and flips rows to
            // Crashed/Stopped so EnsureInstanceAsync below correctly
            // re-spawns. Without this wait the bootstrap sees the
            // stale Running and skips StartAsync, leaving the python
            // router with no actual workers to admit.
            try
            {
                await bootGate.WaitForSignalAsync(BootSignals.ManagedLlmAdoption, stoppingToken)
                    .WaitAsync(TimeSpan.FromSeconds(45), stoppingToken);
            }
            catch (TimeoutException)
            {
                _logger.LogWarning(
                    "E2ELlmBootstrap: reconciler adoption did not complete in 45s — proceeding anyway");
            }

            // Verify GGUFs are present on disk BEFORE we mark them
            // Status=Complete in DB. Without this guard, an empty
            // dev-data/models directory would still let the seeder
            // succeed, and the failure would only surface inside the
            // spawned llama-server with a cryptic "model file not found"
            // exit code that's easy to misdiagnose.
            ValidateModelFilesPresent(managedLlmOptions, [
                "Qwen3.5-9B-Q4_K_M.gguf",
                "nomic-embed-text-v1.5.Q8_0.gguf",
            ]);

            // Reap any pre-existing managed instances whose Name isn't
            // in the canonical E2E set. This catches name drift across
            // bootstrap revisions — e.g. an old "qwen-text" instance
            // left behind when we renamed to "e2e-text" would otherwise
            // run alongside the new instance forever (the reconciler
            // adopts both, so neither becomes orphaned), and we'd burn
            // memory + ports on stale GGUF servers we no longer use.
            // The orchestrator.DeleteAsync call cascades the LlmServer
            // row + force-removes the spawned container.
            var canonicalNames = new HashSet<string>(StringComparer.Ordinal)
            {
                "e2e-text", "e2e-embed",
            };
            var stale = await db.ManagedLlmInstances
                .Where(i => !canonicalNames.Contains(i.Name))
                .Select(i => new { i.Id, i.Name })
                .ToListAsync(stoppingToken);
            foreach (var s in stale)
            {
                _logger.LogWarning(
                    "E2ELlmBootstrap: removing non-canonical managed instance {Name} (id={Id})",
                    s.Name, s.Id);
                try
                {
                    await lifecycle.DeleteAsync(s.Id, stoppingToken);
                }
                catch (Exception exc)
                {
                    _logger.LogWarning(exc,
                        "E2ELlmBootstrap: DeleteAsync({Id}) failed; the reconciler will reap on its next pass",
                        s.Id);
                }
            }

            await EnsureInstanceAsync(
                db,
                instanceManager,
                lifecycle,
                instanceName: "e2e-text",
                fileName: "Qwen3.5-9B-Q4_K_M.gguf",
                displayName: "Qwen3.5 9B (Q4_K_M) — E2E",
                architecture: "qwen3",
                quantization: "Q4_K_M",
                sizeBytes: 5_627_044_256L,
                capabilities: LlmModelType.TextGeneration,
                contextSize: 8192,
                // Parallel=4 so a dashboard fan-out (6 concurrent recommendation
                // calls) doesn't serialize 3-deep behind a 2-wide queue. CPU
                // inference still serializes at the model level, but at least
                // request handling overlaps the prompt-eval phases.
                parallel: 4,
                embeddingMode: false,
                embeddingDimension: null,
                stoppingToken);

            await EnsureInstanceAsync(
                db,
                instanceManager,
                lifecycle,
                instanceName: "e2e-embed",
                fileName: "nomic-embed-text-v1.5.Q8_0.gguf",
                displayName: "Nomic Embed v1.5 (Q8_0) — E2E",
                architecture: "nomic-embed",
                quantization: "Q8_0",
                sizeBytes: 146_146_432L,
                capabilities: LlmModelType.Embedding,
                contextSize: 2048,
                // Embedding is fast (<100ms per call) — 4-wide is plenty for
                // the dashboard's batch embedding of seeded boats.
                parallel: 4,
                embeddingMode: true,
                embeddingDimension: 768,
                stoppingToken);

            // Wait for the python-scraper LLM router to pick up the new
            // LlmServer rows. Backend pushes via LlmRouterStatusPushService
            // when CreateAsync saves; python's IsLlmServiceReadyAsync flips
            // true once it has at least one healthy server. If we don't
            // wait, the first scenario can race the push and 503 on
            // /api/recommendations/insights.
            await WaitForPythonRouterReadyAsync(scope.ServiceProvider, stoppingToken);

            _logger.LogInformation(
                "E2ELlmBootstrap: managed-LLM topology ready (text=e2e-text, embed=e2e-embed); python router ready");
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutdown — not a failure.
        }
        catch (Exception exc)
        {
            // Hard fail: log loudly and let the container's healthcheck
            // refuse to flip green. compose up --wait aborts and the
            // operator sees the bootstrap problem instead of a cascade
            // of 503s deep in the suite.
            _logger.LogCritical(exc,
                "E2ELlmBootstrap FAILED — backend will refuse to become healthy");
            throw;
        }
    }

    /// <summary>
    /// True when the Docker daemon still has a container with the given id.
    /// Used to detect stale Running rows that point at a container someone
    /// removed out of band (manual `docker rm -f`, host reboot before
    /// reconciler ticked, etc.).
    /// </summary>
    private async Task<bool> ContainerExistsAsync(string containerId, CancellationToken ct)
    {
        try
        {
            var inventory = _services.GetRequiredService<IDockerContainerInventory>();
            var inspect = await inventory.InspectAsync(containerId, ct);
            return inspect is not null;
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc,
                "ContainerExistsAsync({ContainerId}) probe failed — treating as missing",
                containerId);
            return false;
        }
    }

    /// <summary>
    /// Fail fast if the GGUFs we're about to register as Status=Complete
    /// aren't actually on disk. Without this, the failure surfaces
    /// inside the spawned llama-server (model not found → exit 1) and
    /// the operator only sees a Crashed instance status.
    /// </summary>
    private void ValidateModelFilesPresent(ManagedLlmOptions options, IReadOnlyList<string> required)
    {
        var basePath = options.ModelsPathOnBackend;
        var missing = new List<string>();
        foreach (var fileName in required)
        {
            var fullPath = Path.Combine(basePath, fileName);
            if (!File.Exists(fullPath))
            {
                missing.Add(fullPath);
            }
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                "E2ELlmBootstrap: required GGUF model files are missing on disk. " +
                "Expected at the backend's mounted models path " +
                $"(ManagedLlm:ModelsPathOnBackend = {basePath}). Missing files:\n  - " +
                string.Join("\n  - ", missing) +
                "\n\nThe E2E stack mounts ./dev-data/models into the backend container; " +
                "make sure the GGUFs are present on the host before bringing the stack up. " +
                "Pull them via the dev stack's admin UI or copy from a teammate.");
        }
    }

    /// <summary>
    /// After CreateAsync + StartAsync return, the python-scraper LLM
    /// router has been notified via push but may not have finished
    /// integrating the new LlmServer rows. Poll PingRouterAsync until
    /// it reports at least one admitting worker, with a reasonable cap.
    /// Without this, the very first scenario can race the push and 503.
    /// </summary>
    private async Task WaitForPythonRouterReadyAsync(IServiceProvider sp, CancellationToken ct)
    {
        var python = sp.GetService<ILlmRouterClient>();
        if (python is null)
        {
            _logger.LogWarning("E2ELlmBootstrap: ILlmRouterClient not registered, skipping router readiness probe");
            return;
        }

        var deadline = DateTime.UtcNow.AddSeconds(60);
        var attempts = 0;
        while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
        {
            attempts++;
            try
            {
                if (await python.PingRouterAsync(ct))
                {
                    _logger.LogInformation(
                        "E2ELlmBootstrap: python router admitting traffic after {Attempts} probe(s)",
                        attempts);
                    return;
                }
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc, "PingRouterAsync attempt {Attempt} threw — retrying", attempts);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), ct);
        }

        throw new InvalidOperationException(
            $"E2ELlmBootstrap: python-scraper LLM router never admitted a worker after {attempts} probes. " +
            "Check that python-scraper-e2e is on the sailnexus-llm network, that the spawned " +
            "llama-server containers (sailnexus-llama-*) are reachable from python by container DNS, " +
            "and that LlmRouterStatusPushService delivered the LlmServer rows.");
    }

    private async Task EnsureInstanceAsync(
        SailboatNexusContext db,
        IManagedLlmInstanceManager instanceManager,
        IManagedLlmLifecycle lifecycle,
        string instanceName,
        string fileName,
        string displayName,
        string architecture,
        string quantization,
        long sizeBytes,
        LlmModelType capabilities,
        int contextSize,
        int parallel,
        bool embeddingMode,
        int? embeddingDimension,
        CancellationToken ct)
    {
        var existing = await db.ManagedLlmInstances
            .Include(i => i.LlmServer)
            .FirstOrDefaultAsync(i => i.Name == instanceName, ct);

        if (existing is not null)
        {
            _logger.LogInformation(
                "E2ELlmBootstrap: instance {Name} already exists (id={Id}, status={Status}, containerId={ContainerId})",
                instanceName, existing.Id, existing.Status, existing.ContainerId ?? "<none>");

            // If the row says Running but no ContainerId is recorded,
            // OR the recorded container is not actually present on the
            // engine, the row is stale (e.g. operator force-removed the
            // container between runs and the reconciler hasn't ticked
            // yet). Force the row back to Stopped so StartAsync below
            // re-spawns. The orchestrator's StartAsync skips when
            // status is Running/Starting, so we MUST reset before calling.
            var needsRestart = existing.Status switch
            {
                ManagedInstanceStatus.Stopped or ManagedInstanceStatus.Failed
                    or ManagedInstanceStatus.Crashed => true,
                ManagedInstanceStatus.Running or ManagedInstanceStatus.Starting
                    => string.IsNullOrEmpty(existing.ContainerId)
                       || !await ContainerExistsAsync(existing.ContainerId, ct),
                _ => false,
            };

            if (needsRestart)
            {
                if (existing.Status != ManagedInstanceStatus.Stopped
                    && existing.Status != ManagedInstanceStatus.Failed)
                {
                    _logger.LogWarning(
                        "E2ELlmBootstrap: instance {Name} (id={Id}) has stale status={Status} but no live container — resetting to Stopped",
                        instanceName, existing.Id, existing.Status);
                    existing.Status = ManagedInstanceStatus.Stopped;
                    existing.ContainerId = null;
                    existing.LastError = null;
                    existing.UpdatedAt = DateTime.UtcNow;
                    await db.SaveChangesAsync(ct);
                }
                await lifecycle.StartAsync(existing.Id, ct);
            }
            return;
        }

        var modelFile = await db.LlmModelFiles
            .FirstOrDefaultAsync(f => f.FileName == fileName, ct);

        if (modelFile is null)
        {
            modelFile = new LlmModelFile
            {
                DisplayName = displayName,
                FileName = fileName,
                // ManagedLlmOrchestrator passes ModelsHostPath into the
                // child container's /models bind, so this LocalPath is
                // informational. It still has to be non-empty per the
                // model-file manager's adoption logic.
                LocalPath = $"/var/lib/sailnexus/llm-models/{fileName}",
                SourceUrl = string.Empty,
                Source = ModelSource.Local,
                Architecture = architecture,
                Quantization = quantization,
                SizeBytes = sizeBytes,
                Status = ModelDownloadStatus.Complete,
                ProgressPercent = 100.0,
                BytesDownloaded = sizeBytes,
                SupportedCapabilities = capabilities,
                EmbeddingDimension = embeddingDimension,
                RecommendedContextSize = contextSize,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow,
            };
            db.LlmModelFiles.Add(modelFile);
            await db.SaveChangesAsync(ct);
            _logger.LogInformation(
                "E2ELlmBootstrap: registered LlmModelFile {File} (id={Id})",
                fileName, modelFile.Id);
        }

        var request = new ManagedInstanceCreateRequest(
            Name: instanceName,
            ModelFileId: modelFile.Id,
            Variant: LlmRuntimeVariant.Cpu,
            ContextSize: contextSize,
            Parallel: parallel,
            GpuLayers: 0,
            EmbeddingMode: embeddingMode,
            RerankerMode: false,
            MainGpuIndex: null,
            AdditionalArgs: null,
            MemoryLimitBytes: 0,
            CpuLimit: 0,
            Capabilities: capabilities);

        var instance = await instanceManager.CreateAsync(request, ct);
        _logger.LogInformation(
            "E2ELlmBootstrap: created instance {Name} (id={Id}, port={Port})",
            instance.Name, instance.Id, instance.HostPort);

        // Synchronously start + wait for healthy. StartAsync internally
        // waits up to 90 seconds for the llama-server HTTP probe to
        // come up, so on return either the instance is Running or it
        // failed (in which case we bubble the exception up to the
        // healthcheck).
        await lifecycle.StartAsync(instance.Id, ct);
    }
}
