using SailNexus.Models.Configuration;

namespace SailNexus.Services.Configuration;

/// <inheritdoc />
public sealed class SystemSettingsLiveStore : ISystemSettingsLiveStore
{
    private readonly ILogger<SystemSettingsLiveStore> _logger;
    private SystemSettings _current = new();

    public SystemSettingsLiveStore(ILogger<SystemSettingsLiveStore> logger)
    {
        _logger = logger;
    }

    public SystemSettings Current => Volatile.Read(ref _current);

    public event Action<SystemSettings>? Changed;

    public void Update(SystemSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Volatile.Write(ref _current, settings);
        _logger.LogDebug(
            "SystemSettingsLiveStore updated: MaxConcurrentScrapers={Max}, DefaultTimeout={Timeout}, RetryAttempts={Retry}, MinDelayBetweenScrapersSeconds={MinDelay}",
            settings.MaxConcurrentScrapers,
            settings.DefaultTimeout,
            settings.RetryAttempts,
            settings.MinDelayBetweenScrapersSeconds);

        // Fire synchronously so subscribers (gate, Polly rebuild) finish before
        // the caller's UpdateSystemSettingsAsync returns to the controller.
        var handler = Changed;
        if (handler != null)
        {
            try
            {
                handler(settings);
            }
            catch (Exception ex)
            {
                // A misbehaving subscriber must not poison the save flow.
                _logger.LogError(ex, "SystemSettingsLiveStore subscriber threw during Changed event");
            }
        }
    }
}
