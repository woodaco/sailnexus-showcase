using SailNexus.Managers.Abstract.Configuration;

namespace SailNexus.Services.Configuration;

/// <summary>
/// Hydrates <see cref="ISystemSettingsLiveStore"/> from the database at
/// startup. Required because singleton DI constructors can't do async DB work
/// and the scraper concurrency gate must be sized correctly before any
/// scraper request can land.
///
/// Runs once on <see cref="StartAsync"/> and is a no-op on <see cref="StopAsync"/>.
/// </summary>
public sealed class SystemSettingsLiveStoreInitializer : IHostedService
{
    private readonly IServiceProvider _services;
    private readonly ISystemSettingsLiveStore _liveStore;
    private readonly ILogger<SystemSettingsLiveStoreInitializer> _logger;

    public SystemSettingsLiveStoreInitializer(
        IServiceProvider services,
        ISystemSettingsLiveStore liveStore,
        ILogger<SystemSettingsLiveStoreInitializer> logger)
    {
        _services = services;
        _liveStore = liveStore;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _services.CreateScope();
            var systemSettings = scope.ServiceProvider.GetRequiredService<ISystemSettingsManager>();
            var settings = await systemSettings.GetSystemSettingsAsync();
            _liveStore.Update(settings);

            _logger.LogInformation(
                "SystemSettingsLiveStore hydrated: MaxConcurrentScrapers={Max}, DefaultTimeout={Timeout}s, RetryAttempts={Retry}, MinDelayBetweenScrapersSeconds={MinDelay}s",
                settings.MaxConcurrentScrapers,
                settings.DefaultTimeout,
                settings.RetryAttempts,
                settings.MinDelayBetweenScrapersSeconds);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to hydrate SystemSettingsLiveStore on startup; consumers will use model defaults until the next settings change");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
