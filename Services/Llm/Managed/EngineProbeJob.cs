using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Llm.Managed;

public interface IEngineProbeJob
{
    /// <summary>
    /// Enqueue a non-blocking probe. Returns the probe id the UI will see
    /// on subsequent SignalR events. Duplicate enqueues while a probe is
    /// already in flight return the existing probeId instead of spawning
    /// a second container.
    /// </summary>
    Guid Enqueue(int engineId);
}

/// <summary>
/// Runs <see cref="IGpuProber"/> off the HTTP request thread and streams
/// lifecycle events to the admin UI via <see cref="IManagedLlmBroadcaster"/>.
/// Serializes per-engine so rapid double-clicks don't create racing probes.
/// </summary>
public class EngineProbeJob : IEngineProbeJob
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IManagedLlmBroadcaster _broadcaster;
    private readonly ILogger<EngineProbeJob> _logger;

    // Engine id → currently-running probe id. Prevents the admin from
    // spawning concurrent nvidia-smi containers against the same engine
    // through the "Probe" button + any automatic re-probe.
    private static readonly ConcurrentDictionary<int, Guid> _inflight = new();

    public EngineProbeJob(
        IServiceScopeFactory scopeFactory,
        IManagedLlmBroadcaster broadcaster,
        ILogger<EngineProbeJob> logger)
    {
        _scopeFactory = scopeFactory;
        _broadcaster = broadcaster;
        _logger = logger;
    }

    public Guid Enqueue(int engineId)
    {
        var probeId = Guid.NewGuid();

        // If a probe is already in flight for this engine, return its id
        // and do not start a second one. UI collapses the dedupe naturally
        // because both buttons are watching the same probeId stream.
        var tracked = _inflight.GetOrAdd(engineId, probeId);
        if (tracked != probeId)
        {
            return tracked;
        }

        _ = Task.Run(() => RunAsync(engineId, probeId));
        return probeId;
    }

    private async Task RunAsync(int engineId, Guid probeId)
    {
        var ct = CancellationToken.None;
        try
        {
            await _broadcaster.EngineProbeStartedAsync(engineId, probeId, ct);

            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var factory = scope.ServiceProvider.GetRequiredService<IDockerRuntimeFactory>();
            var prober = scope.ServiceProvider.GetRequiredService<IGpuProber>();

            var engine = await db.DockerEngines.FirstOrDefaultAsync(e => e.Id == engineId, ct);
            if (engine is null)
            {
                await _broadcaster.EngineProbeCompletedAsync(engineId, probeId, ok: false,
                    error: "Engine row not found", gpuCount: 0, ct);
                return;
            }

            // Stage 1 — reachability. The prober itself also does this but
            // we want a progress event before the (potentially slow) image
            // pull + container spawn.
            await _broadcaster.EngineProbeProgressAsync(engineId, probeId, "connect", ct);
            bool reachable;
            string? connectError = null;
            try
            {
                var setup = await factory.GetSetupAsync(engineId, ct);
                reachable = await setup.IsAvailableAsync(ct);
                if (!reachable) connectError = "Engine did not respond to /_ping";
            }
            catch (Exception exc)
            {
                reachable = false;
                connectError = ClassifyProbeError(exc);
            }

            engine.IsReachable = reachable;
            engine.LastChecked = DateTime.UtcNow;
            if (!reachable)
            {
                engine.LastError = connectError ?? "Engine unreachable";
                engine.GpusJson = "[]";
                engine.UpdatedAt = DateTime.UtcNow;
                await db.SaveChangesAsync(ct);
                await _broadcaster.EngineCapacityChangedAsync(engineId, ct);
                await _broadcaster.EngineProbeCompletedAsync(engineId, probeId, ok: false,
                    error: connectError, gpuCount: 0, ct);
                return;
            }
            await db.SaveChangesAsync(ct);

            // Stage 2 — nvidia-smi probe. IGpuProber handles image pull,
            // container spawn, log capture, and cleanup; it persists
            // GpusJson + LastError on its own scope.
            await _broadcaster.EngineProbeProgressAsync(engineId, probeId, "nvidia-smi", ct);
            await prober.ProbeAsync(engineId, ct);

            // Reload so we report a result based on what the prober wrote.
            var fresh = await db.DockerEngines.AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == engineId, ct);
            var gpus = GpuInventory.Parse(fresh?.GpusJson);
            var ok = string.IsNullOrEmpty(fresh?.LastError);

            await _broadcaster.EngineCapacityChangedAsync(engineId, ct);
            await _broadcaster.EngineProbeCompletedAsync(engineId, probeId,
                ok: ok, error: fresh?.LastError, gpuCount: gpus.Count, ct);
        }
        catch (Exception exc)
        {
            _logger.LogError(exc, "EngineProbeJob failed for engine {Id}", engineId);
            try
            {
                await _broadcaster.EngineProbeCompletedAsync(engineId, probeId, ok: false,
                    error: $"{exc.GetType().Name}: {exc.Message}", gpuCount: 0, ct);
            }
            catch (Exception ex) { _logger.LogWarning(ex, "Engine probe cleanup failed"); }
        }
        finally
        {
            _inflight.TryRemove(new KeyValuePair<int, Guid>(engineId, probeId));
        }
    }

    private static string ClassifyProbeError(Exception exc)
    {
        while (exc.InnerException is not null
               && exc is System.Net.Http.HttpRequestException or AggregateException)
        {
            exc = exc.InnerException;
        }
        return exc switch
        {
            System.Net.Sockets.SocketException se => se.SocketErrorCode switch
            {
                System.Net.Sockets.SocketError.ConnectionRefused =>
                    "Connection refused — dockerd is not listening on this port.",
                System.Net.Sockets.SocketError.HostNotFound =>
                    "Hostname did not resolve. Check DNS / /etc/hosts for the engine URI.",
                System.Net.Sockets.SocketError.TimedOut =>
                    "Connection timed out — firewall blocking the engine port?",
                _ => $"Socket error: {se.SocketErrorCode}",
            },
            System.Security.Authentication.AuthenticationException ae when ae.Message.Contains("name", StringComparison.OrdinalIgnoreCase) =>
                "Server certificate SAN does not match the hostname in the URI.",
            System.Security.Authentication.AuthenticationException =>
                "TLS handshake failed. Check CA / client cert / client key bundles.",
            Docker.DotNet.DockerApiException d when (int)d.StatusCode == 403 =>
                "Client certificate rejected by the remote daemon.",
            _ => $"{exc.GetType().Name}: {exc.Message}",
        };
    }
}
