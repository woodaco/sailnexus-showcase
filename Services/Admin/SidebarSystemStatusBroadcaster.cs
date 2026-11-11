using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;

namespace SailNexus.Services.Admin;

/// <summary>
/// Pushes a fresh <see cref="DTOs.Admin.SystemStatus.SidebarSystemStatusDto"/>
/// snapshot onto the <c>ScraperHub.MonitoringGroup</c> every
/// <see cref="BroadcastInterval"/>. Admin clients subscribe via the
/// <see cref="SignalRMethods.Scraper.SidebarSystemStatusUpdate"/> method
/// name so the sidebar widget refreshes without waiting for the next
/// 10s poll.
/// </summary>
/// <remarks>
/// We deliberately keep this timer-driven for v1 — event-driven push
/// (Hangfire IApplyStateFilter, ScraperStreamConsumer hook,
/// ManagedLlmReconciler hook) is an obvious v2 but would touch four
/// unrelated subsystems for a marginal latency win. Polling at 10s
/// matches the cache TTL on the controller, so duplicate work is
/// already deduplicated by <c>ICacheService</c>.
/// </remarks>
public sealed class SidebarSystemStatusBroadcaster : BackgroundService
{
    private static readonly TimeSpan BroadcastInterval = TimeSpan.FromSeconds(10);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHubContext<ScraperHub> _hub;
    private readonly ILogger<SidebarSystemStatusBroadcaster> _logger;

    public SidebarSystemStatusBroadcaster(
        IServiceScopeFactory scopeFactory,
        IHubContext<ScraperHub> hub,
        ILogger<SidebarSystemStatusBroadcaster> logger)
    {
        _scopeFactory = scopeFactory;
        _hub = hub;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Initial delay so the host has time to bind hubs + warm caches
        // before we start emitting.
        try { await Task.Delay(TimeSpan.FromSeconds(15), stoppingToken); }
        catch (OperationCanceledException) { return; }

        using var timer = new PeriodicTimer(BroadcastInterval);
        while (await SafeWaitAsync(timer, stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<ISidebarSystemStatusService>();
                var snapshot = await service.GetAsync(stoppingToken);
                await _hub.Clients.Group("MonitoringGroup")
                    .SendAsync(SignalRMethods.Scraper.SidebarSystemStatusUpdate, snapshot, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exc)
            {
                _logger.LogWarning(exc, "Sidebar system status broadcast tick failed");
            }
        }
    }

    private static async Task<bool> SafeWaitAsync(PeriodicTimer timer, CancellationToken ct)
    {
        try { return await timer.WaitForNextTickAsync(ct); }
        catch (OperationCanceledException) { return false; }
    }
}
