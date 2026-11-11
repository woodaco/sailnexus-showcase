using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Boot;
using SailNexus.Models.Configuration;
using SailNexus.Services.Audit;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Periodically auto-stops Running managed LLM instances that haven't
/// received a request within <see cref="ManagedLlmDefaults.IdleStopMinutes"/>.
///
/// Mechanism:
///   1. Each routed LLM request stamps <c>managed-llm:lastreq:{instanceId}</c>
///      via <see cref="IManagedLlmHealthProbe.MarkInstanceRequestAsync"/>.
///   2. Every 5 minutes we scan every Running instance, read its lastReq,
///      and if it's older than the threshold (or missing — a stamped key
///      ages out at 2h, so missing means "definitely no recent traffic"),
///      we call <see cref="IManagedLlmLifecycle.StopAsync"/> and emit an
///      audit-trail entry tagged with the reason.
///
/// Additive to <see cref="ManagedLlmReconcilerHostedService"/>'s
/// crashed-flip / orphan-cleanup logic — the reaper never marks anything
/// Crashed; it stops cleanly through the orchestrator so the LlmServer row
/// flips Disabled and Python's router drops the instance from rotation.
/// </summary>
public class ManagedLlmIdleReaperHostedService : BackgroundService
{
    /// <summary>How often the reaper sweeps Running instances.</summary>
    public static readonly TimeSpan SweepInterval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IBootGate _bootGate;
    private readonly ManagedLlmOptions _options;
    private readonly ILogger<ManagedLlmIdleReaperHostedService> _logger;

    public ManagedLlmIdleReaperHostedService(
        IServiceScopeFactory scopeFactory,
        IBootGate bootGate,
        IOptions<ManagedLlmOptions> options,
        ILogger<ManagedLlmIdleReaperHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _bootGate = bootGate;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            _logger.LogInformation(
                "Managed LLM runtime disabled via config — idle reaper exiting");
            return;
        }

        // Wait for the reconciler's FIRST steady-state sweep to complete.
        // Without this, the reaper acted on stale Status=Running rows from
        // the previous boot — LastStartedAt was ancient, the container
        // didn't actually exist, and Stop threw against a phantom container
        // (logged as WRN "Stop for N encountered error" in the cold-boot
        // feed). The reconciler's first sweep resets those stale rows to
        // Stopped, so this gate guarantees we never sweep pre-reconcile DB.
        try
        {
            await _bootGate.WaitForSignalAsync(
                BootSignals.ManagedLlmInitialReconcile, stoppingToken);
        }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_options.Defaults.IdleStopMinutes > 0)
                {
                    await SweepAsync(stoppingToken);
                }
            }
            catch (Exception exc)
            {
                _logger.LogError(exc, "Managed LLM idle reaper sweep failed");
            }

            try { await Task.Delay(SweepInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        var threshold = TimeSpan.FromMinutes(_options.Defaults.IdleStopMinutes);
        var now = DateTime.UtcNow;

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var cache = scope.ServiceProvider.GetRequiredService<ICacheService>();
        var lifecycle = scope.ServiceProvider.GetRequiredService<IManagedLlmLifecycle>();
        var audit = scope.ServiceProvider.GetService<IAuditTrailService>();

        var running = await db.ManagedLlmInstances
            .Where(i => i.Status == ManagedInstanceStatus.Running)
            .ToListAsync(ct);

        if (running.Count == 0) return;

        foreach (var inst in running)
        {
            // A freshly-Running instance whose LastStartedAt is younger than
            // the threshold should never be considered idle, even if it has
            // never been called yet — boot-time grace.
            var lastStarted = inst.LastStartedAt ?? inst.UpdatedAt;
            if (lastStarted > now - threshold) continue;

            DateTime? lastReq;
            try
            {
                lastReq = await cache.GetAsync<DateTime?>(
                    ManagedLlmHelpers.LastRequestCacheKey(inst.Id), ct);
            }
            catch (Exception exc)
            {
                _logger.LogDebug(exc,
                    "Idle reaper: cache read failed for instance {Id} — skipping this cycle",
                    inst.Id);
                continue;
            }

            // Treat a missing key the same as "lastReq == lastStarted":
            // the instance has been up at least <threshold> with zero
            // recorded requests, so it's idle.
            var effectiveLast = lastReq ?? lastStarted;
            var idleFor = now - effectiveLast;

            if (idleFor < threshold) continue;

            _logger.LogInformation(
                "Idle reaper stopping instance {Id} ({Name}) — idle for {Idle} (threshold {Threshold})",
                inst.Id, inst.Name, idleFor, threshold);

            try
            {
                await lifecycle.StopAsync(inst.Id, ct);

                if (audit is not null)
                {
                    var reason =
                        $"Auto-stopped by idle reaper after {(int)idleFor.TotalMinutes} min " +
                        $"of inactivity (threshold {(int)threshold.TotalMinutes} min).";
                    try
                    {
                        await audit.LogSystemActionAsync(
                            action: "ManagedLlm.IdleAutoStop",
                            details: $"instance={inst.Id} name={inst.Name} {reason}",
                            userId: "system:managed-llm-idle-reaper");
                    }
                    catch (Exception auditExc)
                    {
                        _logger.LogDebug(auditExc,
                            "Idle reaper: audit log write failed for instance {Id}",
                            inst.Id);
                    }
                }

                // Clear the stamp so a later restart of the same instance
                // gets a clean slate.
                try
                {
                    await cache.RemoveAsync(
                        ManagedLlmHelpers.LastRequestCacheKey(inst.Id), ct);
                }
                catch (Exception ex) { _logger.LogWarning(ex, "Best-effort idle reaper action failed for instance {Id}", inst.Id); }
            }
            catch (Exception exc)
            {
                _logger.LogWarning(exc,
                    "Idle reaper StopAsync failed for instance {Id} — will retry next cycle",
                    inst.Id);
            }
        }
    }
}
