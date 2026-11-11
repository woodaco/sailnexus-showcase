using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Configuration;
using SailNexus.Managers.Abstract.Configuration;
using SailNexus.Models.Configuration;
using SailNexus.Services.Configuration;

namespace SailNexus.Managers.Concrete.Configuration;

/// <summary>
/// Owns the ServiceUrlConfiguration row — behavior-preserving lift from
/// <c>ConfigurationManager.AntiBot.cs</c> as part of T-0688
/// (Wave F sub-slice 2 — Config family).
/// </summary>
public sealed class ServiceUrlConfigurationManager : IServiceUrlConfigurationManager
{
    private readonly SailboatNexusContext _context;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IPythonConfigReloadNotifier _pythonReload;
    private readonly ILogger<ServiceUrlConfigurationManager> _logger;

    public ServiceUrlConfigurationManager(
        SailboatNexusContext context,
        IDatabaseConfigurationProvider configProvider,
        IPythonConfigReloadNotifier pythonReload,
        ILogger<ServiceUrlConfigurationManager> logger)
    {
        _context = context;
        _configProvider = configProvider;
        _pythonReload = pythonReload;
        _logger = logger;
    }

    public async Task<ServiceUrlConfiguration> GetServiceUrlConfigurationAsync(CancellationToken cancellationToken = default)
    {
        var config = await _context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = CreateDefaultServiceUrlConfiguration();
            _context.ServiceUrlConfigurations.Add(config);
            await _context.SaveChangesAsync(cancellationToken);
        }

        return config;
    }

    public async Task<ServiceUrlConfiguration> UpdateServiceUrlConfigurationAsync(UpdateServiceUrlConfigurationRequest request, CancellationToken cancellationToken = default)
    {
        var config = await _context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);

        if (config == null)
        {
            config = new ServiceUrlConfiguration { CreatedAt = DateTime.UtcNow };
            _context.ServiceUrlConfigurations.Add(config);
        }

        // Update only provided fields - Internal URLs
        if (request.QdrantUrl != null) config.QdrantUrl = request.QdrantUrl;
        if (request.FlareSolverrUrl != null) config.FlareSolverrUrl = request.FlareSolverrUrl;
        if (request.BackendUrl != null) config.BackendUrl = request.BackendUrl;
        if (request.RedisUrl != null) config.RedisUrl = request.RedisUrl;

        // External URLs
        if (request.QdrantUrlExternal != null) config.QdrantUrlExternal = request.QdrantUrlExternal;
        if (request.FlareSolverrUrlExternal != null) config.FlareSolverrUrlExternal = request.FlareSolverrUrlExternal;
        if (request.RedisUrlExternal != null) config.RedisUrlExternal = request.RedisUrlExternal;

        // Flags and timeouts
        if (request.QdrantEnabled.HasValue) config.QdrantEnabled = request.QdrantEnabled.Value;
        if (request.FlareSolverrEnabled.HasValue) config.FlareSolverrEnabled = request.FlareSolverrEnabled.Value;
        if (request.RedisEnabled.HasValue) config.RedisEnabled = request.RedisEnabled.Value;
        if (request.ConnectionTimeoutSeconds.HasValue) config.ConnectionTimeoutSeconds = request.ConnectionTimeoutSeconds.Value;
        if (request.ReadTimeoutSeconds.HasValue) config.ReadTimeoutSeconds = request.ReadTimeoutSeconds.Value;

        config.UpdatedAt = DateTime.UtcNow;

        await ConfigurationSaveHelpers.SaveWithFallbackAsync(_context, _logger, config, "ServiceUrlConfigurations", cancellationToken);
        _configProvider.InvalidateCache();

        _logger.LogInformation("Service URL configuration updated: Qdrant={Qdrant}, FlareSolverr={FlareSolverr}",
            config.QdrantUrl, config.FlareSolverrUrl);

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    public async Task<ServiceUrlConfiguration> ResetServiceUrlToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _context.ServiceUrlConfigurations.OrderBy(c => c.Id).FirstOrDefaultAsync(cancellationToken);
        if (existing != null)
        {
            _context.ServiceUrlConfigurations.Remove(existing);
        }

        var config = CreateDefaultServiceUrlConfiguration();
        _context.ServiceUrlConfigurations.Add(config);
        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Service URL configuration reset to defaults");

        // Notify Python service of config change so its ConfigLoader hot-reloads the snapshot.
        _ = _pythonReload.NotifyPythonServiceConfigReloadAsync();

        return config;
    }

    private static ServiceUrlConfiguration CreateDefaultServiceUrlConfiguration()
    {
        return new ServiceUrlConfiguration
        {
            QdrantUrl = "http://qdrant:6333",
            FlareSolverrUrl = "http://flaresolverr:8191",
            BackendUrl = "http://host.docker.internal:7107",
            RedisUrl = "redis://redis:6379",
            QdrantUrlExternal = "http://localhost:6333",
            FlareSolverrUrlExternal = "http://localhost:8191",
            RedisUrlExternal = "redis://localhost:6379",
            QdrantEnabled = true,
            FlareSolverrEnabled = true,
            RedisEnabled = true,
            ConnectionTimeoutSeconds = 30,
            ReadTimeoutSeconds = 60,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
    }
}
