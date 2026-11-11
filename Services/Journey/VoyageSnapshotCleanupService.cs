using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Services.Journey;

/// <summary>
/// Periodic sweep that deletes <c>VoyageSnapshot</c> rows past their grace
/// window. Snapshots are minted with a 90-day TTL (see
/// <see cref="JourneySnapshotManager"/>); this service waits an additional
/// 7-day grace after <c>ExpiresAt</c> before removing them so any link still
/// cached in a chat / email client gracefully returns 404 rather than
/// disappearing in the same instant the TTL flips.
///
/// W8-4: pure janitor — no business logic, no broadcasts, no public surface.
/// Runs once at startup (after a small delay so app boot isn't slowed) and
/// then every 6 hours.
/// </summary>
public sealed class VoyageSnapshotCleanupService : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan GracePeriod = TimeSpan.FromDays(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<VoyageSnapshotCleanupService> _logger;

    public VoyageSnapshotCleanupService(
        IServiceScopeFactory scopeFactory,
        ILogger<VoyageSnapshotCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "VoyageSnapshotCleanupService starting (grace {GraceDays}d, interval {Interval})",
            GracePeriod.TotalDays, SweepInterval);

        try { await Task.Delay(StartupDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await SweepOnceAsync(stoppingToken);
                if (deleted > 0)
                {
                    _logger.LogInformation(
                        "VoyageSnapshot sweep deleted {Count} expired row(s)", deleted);
                }
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                _logger.LogError(ex, "VoyageSnapshot sweep failed; will retry next interval");
            }

            try { await Task.Delay(SweepInterval, stoppingToken); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task<int> SweepOnceAsync(CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

        var cutoff = DateTime.UtcNow - GracePeriod;
        // Bulk delete via ExecuteDeleteAsync — single SQL DELETE, no change tracker.
        return await context.VoyageSnapshots
            .Where(s => s.ExpiresAt < cutoff)
            .ExecuteDeleteAsync(ct);
    }
}
