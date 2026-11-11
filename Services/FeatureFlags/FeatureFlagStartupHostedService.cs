using Microsoft.Extensions.Hosting;

namespace SailNexus.Services.FeatureFlags;

/// <summary>
/// Runs once at host startup to hydrate the <see cref="IFeatureFlagService"/>
/// in-memory cache from the <c>FeatureFlagStates</c> table. Without this,
/// every flag would report its registry default until the first admin
/// fetched the list via the API.
/// </summary>
public sealed class FeatureFlagStartupHostedService : IHostedService
{
    private readonly IFeatureFlagService _flags;
    private readonly ILogger<FeatureFlagStartupHostedService> _logger;

    public FeatureFlagStartupHostedService(
        IFeatureFlagService flags,
        ILogger<FeatureFlagStartupHostedService> logger)
    {
        _flags = flags;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _flags.InitializeAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "Feature flag cache hydration failed — flags will fall back to registry defaults until first admin fetch");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
