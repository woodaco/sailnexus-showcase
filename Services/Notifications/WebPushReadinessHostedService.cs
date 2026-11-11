using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using SailNexus.Data;

namespace SailNexus.Services.Notifications;

/// <summary>
/// One-shot startup probe that surfaces Web Push (VAPID) readiness in the
/// logs. Without this, fresh installs silently skip every push send until an
/// admin manually triggers <c>POST /api/admin/push/generate-keys</c>.
/// </summary>
public sealed class WebPushReadinessHostedService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<WebPushReadinessHostedService> _logger;

    public WebPushReadinessHostedService(
        IServiceScopeFactory scopeFactory,
        ILogger<WebPushReadinessHostedService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            var config = await db.PushNotificationConfigurations
                .AsNoTracking()
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync(cancellationToken);

            if (config is null
                || !config.Enabled
                || string.IsNullOrWhiteSpace(config.VapidPublicKey)
                || string.IsNullOrWhiteSpace(config.VapidPrivateKey))
            {
                _logger.LogWarning(
                    "Web Push: ❌ NOT CONFIGURED — generate VAPID keys via POST /api/admin/push/generate-keys before push notifications can deliver. Until then, push channel will silently skip all sends.");
                return;
            }

            _logger.LogInformation(
                "Web Push: ✅ VAPID configured (subject={Subject})",
                config.VapidSubject);
        }
        catch (Exception ex)
        {
            // Don't block startup on a readiness probe failure.
            _logger.LogWarning(ex, "Web Push readiness probe failed at startup");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
