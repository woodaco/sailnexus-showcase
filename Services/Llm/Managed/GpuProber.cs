using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Populates <see cref="DockerEngine.GpusJson"/> by spawning a one-shot
/// nvidia-smi container on the target engine. Works for local (unix socket)
/// and remote (tcp+TLS) engines identically — the container's GPU device
/// request travels through the Docker API and is interpreted by whatever
/// daemon the client is talking to.
/// </summary>
public interface IGpuProber
{
    /// <summary>
    /// Discover GPUs on the target engine. Updates <see cref="DockerEngine.GpusJson"/>
    /// + <see cref="DockerEngine.LastError"/> in place and persists. Safe to
    /// call on engines that don't have NVIDIA hardware — classifies the
    /// failure distinctly from "reachable but no GPUs."
    /// </summary>
    Task ProbeAsync(int engineId, CancellationToken ct = default);
}

public class GpuProber : IGpuProber
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDockerRuntimeFactory _factory;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger<GpuProber> _logger;

    // Serialize probes per engine — UI double-fires (tab mount + explicit
    // button) shouldn't spawn two overlapping probe containers.
    private static readonly ConcurrentDictionary<int, SemaphoreSlim> _perEngineGate = new();

    public GpuProber(
        IServiceScopeFactory scopeFactory,
        IDockerRuntimeFactory factory,
        IOptions<ManagedLlmOptions> options,
        ILogger<GpuProber> logger)
    {
        _scopeFactory = scopeFactory;
        _factory = factory;
        _options = options.Value;
        _logger = logger;
    }

    public async Task ProbeAsync(int engineId, CancellationToken ct = default)
    {
        var gate = _perEngineGate.GetOrAdd(engineId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            await ProbeCoreAsync(engineId, ct);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task ProbeCoreAsync(int engineId, CancellationToken ct)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var engine = await db.DockerEngines.FirstOrDefaultAsync(e => e.Id == engineId, ct);
        if (engine is null) return;

        string? classifiedError = null;
        string? gpusJson = null;
        string? containerId = null;
        IDockerSetup? setup = null;
        IDockerContainerLifecycle? lifecycle = null;
        IDockerContainerInventory? inventory = null;
        IDockerLogsAndJobs? logs = null;
        int gpuCount = 0;

        try
        {
            setup = await _factory.GetSetupAsync(engineId, ct);
            lifecycle = await _factory.GetContainerLifecycleAsync(engineId, ct);
            inventory = await _factory.GetContainerInventoryAsync(engineId, ct);
            logs = await _factory.GetLogsAndJobsAsync(engineId, ct);

            // Reuse the CUDA server image — already pulled on any engine
            // hosting CUDA instances, and it includes nvidia-smi in the
            // base layer. Avoids dragging in a second multi-hundred-MB
            // image just for the probe.
            var image = string.IsNullOrWhiteSpace(_options.CudaImage)
                ? "ghcr.io/ggml-org/llama.cpp:server-cuda"
                : _options.CudaImage;

            // Skip the pull entirely when the image is already local —
            // Docker's /images/create otherwise makes a network round-trip
            // even for cached images, wasting ~1-2s per probe. UI fires a
            // probe on tab mount + explicit button, so this matters.
            if (!await setup.ImageExistsLocallyAsync(image, ct))
            {
                try { await setup.PullImageAsync(image, progress: null, ct); }
                catch (Exception exc)
                {
                    _logger.LogDebug(exc, "Probe image pull failed on engine {Id}", engineId);
                }
            }

            await setup.EnsureNetworkAsync(_options.LlmNetworkName, ct);

            // Millisecond granularity + a short Guid suffix so rapid re-fires
            // (or concurrent calls across processes) cannot collide on name.
            var rawName = $"sailnexus-gpu-probe-{engineId}-{DateTime.UtcNow:yyyyMMddHHmmssfff}-{Guid.NewGuid():N}";
            var name = rawName.Length > 64 ? rawName[..64] : rawName;

            var spec = new ContainerSpec
            {
                Name = name,
                Image = image,
                // Bypass the image's default ENTRYPOINT (llama-server on
                // ghcr.io/ggml-org/llama.cpp:server-cuda). Without this the
                // container runs `llama-server nvidia-smi --query-gpu=...`
                // which loads CUDA, fails to parse, and exits 1. An empty
                // entrypoint lets Cmd run directly — nvidia-smi is injected
                // on PATH by the NVIDIA Container Runtime for any container
                // that requested GPU access.
                Entrypoint = new[] { "" },
                Args = new[]
                {
                    "nvidia-smi",
                    "--query-gpu=index,name,memory.total,uuid",
                    "--format=csv,noheader,nounits",
                },
                NetworkName = _options.LlmNetworkName,
                ModelsVolumeName = _options.ModelsVolumeName,
                ModelsHostPath = null,
                RequestGpu = true,
                Labels = new Dictionary<string, string>
                {
                    [DockerEngineClient.ManagedLabel] = "true",
                    [DockerEngineClient.StackLabel] = _options.EffectiveStackId,
                    ["com.sailnexus.gpu-probe"] = "true",
                },
            };

            try
            {
                containerId = await lifecycle.CreateContainerAsync(spec, ct);
            }
            catch (Exception exc)
            {
                classifiedError = ClassifyCreateFailure(exc);
                _logger.LogWarning(exc,
                    "GPU probe container create failed on engine {Name}: {Err}",
                    engine.Name, classifiedError);
                gpusJson = "[]";
                return;
            }

            var stdout = new StringBuilder();
            var stderr = new StringBuilder();

            await lifecycle.StartAsync(containerId, ct);

            await foreach (var entry in logs.StreamLogsAsync(containerId, ct))
            {
                if (string.Equals(entry.Stream, "stderr", StringComparison.OrdinalIgnoreCase))
                    stderr.AppendLine(entry.Line);
                else
                    stdout.AppendLine(entry.Line);
            }

            var inspect = await inventory.InspectAsync(containerId, ct);
            var exitCode = (long?)inspect?.State?.ExitCode ?? -1L;

            if (exitCode != 0)
            {
                classifiedError = ClassifyExitFailure(exitCode, stderr.ToString());
                gpusJson = "[]";
            }
            else if (stdout.Length == 0
                     || stderr.ToString().Contains("No devices were found", StringComparison.OrdinalIgnoreCase))
            {
                classifiedError = "No NVIDIA devices detected on this engine.";
                gpusJson = "[]";
            }
            else
            {
                gpusJson = ParseNvidiaSmiCsv(stdout.ToString());
                classifiedError = null;
                try { gpuCount = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(gpusJson)?.Count ?? 0; }
                catch (Exception ex) { _logger.LogWarning(ex, "GPU count probe failed, defaulting to 0"); gpuCount = 0; }
            }
        }
        catch (Exception exc)
        {
            _logger.LogWarning(exc, "GPU probe on engine {Name} threw unexpectedly", engine.Name);
            classifiedError = $"Unexpected probe error: {exc.Message}";
            gpusJson = "[]";
        }
        finally
        {
            // Always remove the probe container if we managed to create one,
            // regardless of whether start / logs / inspect succeeded. Use a
            // fresh CancellationToken so a canceled probe still cleans up.
            if (containerId is not null && lifecycle is not null)
            {
                try { await lifecycle.RemoveAsync(containerId, force: true, CancellationToken.None); }
                catch (Exception exc)
                {
                    _logger.LogDebug(exc, "Probe container cleanup failed for engine {Id}", engineId);
                }
            }

            engine.GpusJson = gpusJson ?? "[]";
            engine.LastError = classifiedError;
            engine.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(CancellationToken.None);

            stopwatch.Stop();
            _logger.LogInformation(
                "GPU probe for engine {Id} ({Name}) completed in {Ms}ms ({Gpus} devices){Err}",
                engineId, engine.Name, stopwatch.ElapsedMilliseconds, gpuCount,
                classifiedError is null ? "" : $" — {classifiedError}");
        }
    }

    private static string ClassifyExitFailure(long exitCode, string stderr)
    {
        var lowered = stderr.ToLowerInvariant();
        if (lowered.Contains("command not found") || lowered.Contains("no such file"))
            return "nvidia-smi not found in the probe image — this engine may be CPU-only or the image is wrong.";
        if (lowered.Contains("driver/library version mismatch") || lowered.Contains("nvml"))
            return "NVIDIA driver not loaded or mismatched on the engine host.";
        if (lowered.Contains("could not select device driver"))
            return "NVIDIA Container Toolkit is not registered with Docker on the engine host.";
        var snip = stderr.TrimEnd();
        if (snip.Length > 200) snip = snip[..200] + "…";
        return $"GPU probe exited {exitCode}: {snip}";
    }

    private static string ClassifyCreateFailure(Exception exc)
    {
        var msg = exc.Message;
        if (msg.Contains("nvidia", StringComparison.OrdinalIgnoreCase)
            && msg.Contains("runtime", StringComparison.OrdinalIgnoreCase))
        {
            return "Engine's Docker daemon has no nvidia runtime registered (install nvidia-container-toolkit on the host).";
        }
        return $"Could not create probe container: {msg}";
    }

    /// <summary>
    /// Parse nvidia-smi --query-gpu csv output into the shape GpuScheduler
    /// expects: [{index, name, totalMemoryMB, uuid, migUuid?}, ...].
    ///
    /// Classic multi-GPU line: ``0, NVIDIA A100-PCIE-40GB, 40960, GPU-abc…``
    /// MIG slice line:         ``0.1, NVIDIA A100-PCIE-40GB-MIG, 10240, MIG-GPU-abc…/0/0``
    /// MIG UUIDs get surfaced as ``migUuid`` so the scheduler can pass them
    /// straight to Docker's ``DeviceIDs`` field without further translation.
    /// </summary>
    private static string ParseNvidiaSmiCsv(string csv)
    {
        var rows = new List<Dictionary<string, object>>();
        foreach (var rawLine in csv.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = rawLine.Split(',', 4, StringSplitOptions.TrimEntries);
            if (parts.Length < 4) continue;

            var indexStr = parts[0];
            var name = parts[1];
            if (!long.TryParse(parts[2], out var memMb)) memMb = 0;
            var uuid = parts[3];

            var row = new Dictionary<string, object>
            {
                ["index"] = indexStr,
                ["name"] = name,
                ["totalMemoryMB"] = memMb,
                ["uuid"] = uuid,
            };
            if (uuid.StartsWith("MIG-", StringComparison.OrdinalIgnoreCase))
            {
                row["migUuid"] = uuid;
            }
            rows.Add(row);
        }
        return JsonSerializer.Serialize(rows);
    }
}
